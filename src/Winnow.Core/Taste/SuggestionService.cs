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

    public static IReadOnlyList<TimeSpan> DefaultRetryDelays => ProviderRetry.DefaultDelays;
}

/// <summary>A suggestion that is not stored yet, with the description it was made with.</summary>
/// <param name="Suggestion">Null when there is none; then <paramref name="Error"/> says why.</param>
public sealed record ProposedSuggestion(Suggestion? Suggestion, TasteText? Taste, LlmError? Error);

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
    private readonly ProviderRetry _retry = new(settings.RetryDelays, time, logger);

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

        // A gist that is being reprocessed gets a new suggestion with it.
        if (item.SuggestionState != SuggestionState.Pending && item.ReprocessState != ReprocessState.Pending)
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

        var proposed = await ProposeAsync(item, gist, ct);
        if (proposed.Suggestion is null)
        {
            return false;
        }

        await taste.AddSuggestionAsync(proposed.Suggestion, proposed.Taste!, ct);
        return true;
    }

    /// <summary>Makes the suggestion for a gist, which does not have to be stored, and stores nothing.</summary>
    public async Task<ProposedSuggestion> ProposeAsync(Item item, Gist gist, CancellationToken cancellationToken)
    {
        var current = await description.GetAsync(cancellationToken);
        var ratings = RatingSelector.Select(item, await taste.ListRatedAsync(null, cancellationToken), settings.RatingLimit);
        var judged = await JudgeAsync(item, gist, current.Text, ratings, null, cancellationToken);
        if (judged.Verdict is not { } verdict)
        {
            return new ProposedSuggestion(null, null, judged.Error);
        }

        var now = time.GetUtcNow();
        return new ProposedSuggestion(
            Suggestion.Create(ids.NewId(), item.Id, verdict, current.Hash, [.. ratings.Select(r => r.Rating.Id)], now), TasteText.Create(current.Text, !current.IsDefault, now), null);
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
            && await JudgeAsync(item, gist, current.DefaultText, [], checkId, cancellationToken) is { Verdict: { } byDefault }
            && await JudgeAsync(item, gist, current.Text, used, checkId, cancellationToken) is { Verdict: { } byCurrent }
            ? new Judgement(byDefault, byCurrent)
            : null;
    }

    private Task<VerdictResult> JudgeAsync(Item item, Gist gist, string text, IReadOnlyList<RatedItem> ratings, string? checkId, CancellationToken ct) => _retry.RunAsync(
        item.Id, VerdictMaker.TaskName, () => maker.MakeAsync(gist, item.DurationSeconds, text, ratings, ct, checkId), r => r.Error, ct);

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

        var result = await _retry.RunAsync(
            item.Id, AdditionsWriter.TaskName, () => writer.WriteAsync(gist, transcript, item.DurationSeconds, ct, checkId), r => r.Error, ct);
        if (result.Additions is not { } additions)
        {
            return null;
        }

        gist.AddAdditions(additions);
        await items.SaveAdditionsAsync(gist, ct);
        return gist;
    }
}
