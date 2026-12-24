using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;

namespace Winnow.Core.Taste;

/// <param name="RetryDelays">How long to wait before each further try after a temporary provider error.</param>
/// <param name="RatingLimit">The most ratings a verdict is given (FR-019).</param>
public sealed record SuggestionSettings(IReadOnlyList<TimeSpan> RetryDelays, int RatingLimit = SuggestionSettings.DefaultRatingLimit)
{
    public const int DefaultRatingLimit = 30;

    public static IReadOnlyList<TimeSpan> DefaultRetryDelays { get; } = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8)];
}

public enum SuggestAgainOutcome
{
    Requested,
    NotFound,
    NotFinished,
}

/// <summary>
/// Makes the suggestion for a finished gist (003 FR-013 to FR-017): writes the additions first if an older gist has none, asks for the
/// verdict with the owner's description and ratings, and stores it with what it was based on. The gist is only read.
/// </summary>
public sealed class SuggestionService(
    IItemRepository items,
    ITasteRepository taste,
    AdditionsWriter writer,
    VerdictMaker maker,
    TasteDescriptionService description,
    IIdGenerator ids,
    IProcessingSignal signal,
    IItemEvents events,
    SuggestionSettings settings,
    TimeProvider time,
    ILogger<SuggestionService> logger)
{
    /// <summary>The owner asks for a new suggestion. A worker makes it; the current one stays until then.</summary>
    public async Task<SuggestAgainOutcome> RequestAsync(string itemId, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(itemId, cancellationToken) is not { } item)
        {
            return SuggestAgainOutcome.NotFound;
        }

        if (item.Status != ItemStatus.Done)
        {
            return SuggestAgainOutcome.NotFinished;
        }

        if (item.SuggestionState != SuggestionState.Pending)
        {
            item.RequestSuggestion(time.GetUtcNow());
            await items.UpdateAsync(item, cancellationToken);
            signal.Raise();
            events.Publish(new ItemChange(item.Id, ItemChangeKind.Updated));
        }

        return SuggestAgainOutcome.Requested;
    }

    /// <returns>False when no suggestion could be made. That never fails the item: its gist is complete without one (FR-016).</returns>
    public async Task<bool> MakeAsync(Item item, CancellationToken cancellationToken)
    {
        try
        {
            return await MakeCoreAsync(item, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (await items.GetAsync(item.Id, CancellationToken.None) is null)
            {
                logger.LogInformation("Item {ItemId} was deleted while its suggestion was made", item.Id);
            }
            else
            {
                logger.LogError(ex, "The suggestion for item {ItemId} failed unexpectedly", item.Id);
            }

            return false;
        }
    }

    private async Task<bool> MakeCoreAsync(Item item, CancellationToken ct)
    {
        if (await WithAdditionsAsync(item, null, ct) is not { } gist)
        {
            return false;
        }

        var current = await description.GetAsync(ct);
        var ratings = RatingSelector.Select(item, await taste.ListRatedAsync(null, ct), settings.RatingLimit);
        if (await JudgeAsync(item, gist, current.Text, ratings, null, ct) is not { } verdict)
        {
            return false;
        }

        var now = time.GetUtcNow();
        var suggestion = Suggestion.Create(ids.NewId(), item.Id, verdict, current.Hash, [.. ratings.Select(r => r.Rating.Id)], now);
        await taste.AddSuggestionAsync(suggestion, TasteText.Create(current.Text, !current.IsDefault, now), ct);
        return true;
    }

    /// <summary>
    /// Judges a rated gist with the default taste and with the owner's, without storing either (003 FR-030). A missing list of what watching
    /// adds is written first and kept. Returns null when one of these steps failed.
    /// </summary>
    /// <param name="rated">The item to judge. Its own rating is never given to the model.</param>
    /// <param name="ratings">All ratings to learn from.</param>
    public async Task<Judgement?> JudgeTwiceAsync(RatedItem rated, IEnumerable<RatedItem> ratings, CurrentTaste current, string checkId, CancellationToken cancellationToken)
    {
        var item = rated.Item;
        var used = RatingSelector.Select(item, ratings, settings.RatingLimit);
        return await WithAdditionsAsync(item, checkId, cancellationToken) is { } gist
            && await JudgeAsync(item, gist, current.DefaultText, [], checkId, cancellationToken) is { } byDefault
            && await JudgeAsync(item, gist, current.Text, used, checkId, cancellationToken) is { } byCurrent
            ? new Judgement(byDefault, byCurrent)
            : null;
    }

    private async Task<VerdictDraft?> JudgeAsync(Item item, Gist gist, string text, IReadOnlyList<RatedItem> ratings, string? checkId, CancellationToken ct)
    {
        var result = await RetryAsync(
            item.Id, VerdictMaker.TaskName, () => maker.MakeAsync(gist, item.DurationSeconds, text, ratings, ct, checkId), r => r.Error, ct);
        return result.Verdict;
    }

    /// <summary>The item's gist, with its additions written now if it is an older one without them.</summary>
    private async Task<Gist?> WithAdditionsAsync(Item item, string? checkId, CancellationToken ct)
    {
        if (await items.GetGistAsync(item.Id, ct) is not { } gist)
        {
            return null;
        }

        if (gist.Additions is not null)
        {
            return gist;
        }

        if (await items.GetTranscriptAsync(item.Id, ct) is not { } transcript)
        {
            return null;
        }

        var result = await RetryAsync(
            item.Id, AdditionsWriter.TaskName, () => writer.WriteAsync(gist, transcript, item.DurationSeconds, ct, checkId), r => r.Error, ct);
        if (result.Additions is not { } additions)
        {
            return null;
        }

        gist.AddAdditions(additions);
        await items.SaveAdditionsAsync(gist, ct);
        return gist;
    }

    /// <summary>A temporary provider error is tried again after a short wait; any other error is final.</summary>
    private async Task<T> RetryAsync<T>(string itemId, string task, Func<Task<T>> call, Func<T, LlmError?> error, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var result = await call();
            if (error(result) is not { } problem)
            {
                return result;
            }

            if (problem.Kind != LlmErrorKind.Unavailable || attempt >= settings.RetryDelays.Count)
            {
                logger.LogWarning("Task {Task} for item {ItemId} failed: {Kind}", task, itemId, problem.Kind);
                return result;
            }

            await Task.Delay(settings.RetryDelays[attempt], time, ct);
        }
    }
}
