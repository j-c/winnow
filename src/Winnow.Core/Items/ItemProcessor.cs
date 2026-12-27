using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Items;

/// <param name="MinimumSpokenWords">Fewer words of actual speech than this fails the item (sound tags do not count).</param>
public sealed record ItemProcessorSettings(int MinimumSpokenWords);

/// <summary>
/// Runs one claimed item to its end: fetch captions, check there is something to summarise, make the gist, store it, and then make the
/// suggestion and the tags. Without one of these the item is finished all the same (003 FR-016, 005 FR-008).
/// Each committed state change is published so open pages update (research R6). Only captions and video details
/// ever reach the model (FR-020).
/// </summary>
public sealed class ItemProcessor(
    IItemRepository items,
    ICaptionSource captions,
    GistPipeline pipeline,
    SuggestionService suggestions,
    TagService tags,
    Reprocessor reprocessor,
    ITasteRepository taste,
    IItemEvents events,
    ItemProcessorSettings settings,
    TimeProvider time,
    ILogger<ItemProcessor> logger) : IItemProcessor
{
    /// <inheritdoc />
    /// <remarks>Expects an item the queue has just claimed (status <see cref="ItemStatus.FetchingCaptions"/>).</remarks>
    public async Task ProcessAsync(Item item, CancellationToken cancellationToken)
    {
        try
        {
            await RunAsync(item, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (await items.GetAsync(item.Id, CancellationToken.None) is null)
            {
                // Deleted while it was processed: whatever this run produced is not wanted.
                logger.LogInformation("Item {ItemId} was deleted while it was processed; its result is discarded", item.Id);
                return;
            }

            logger.LogError(ex, "Item {ItemId} failed unexpectedly", item.Id);
            await FailAsync(item, FailureCode.InternalError, FailureMessages.For(FailureCode.InternalError), CancellationToken.None);
        }
    }

    /// <inheritdoc />
    /// <remarks>Expects an item the queue has just claimed for this (<see cref="Item.IsMakingSuggestion"/>).</remarks>
    public async Task SuggestAgainAsync(Item item, CancellationToken cancellationToken)
    {
        // Nothing to publish yet: open pages have shown "making a new suggestion" since it was asked for.
        var made = await suggestions.MakeAsync(item, cancellationToken);
        if (await items.GetAsync(item.Id, CancellationToken.None) is null)
        {
            logger.LogInformation("Item {ItemId} was deleted while its suggestion was made; the result is discarded", item.Id);
            return;
        }

        item.FinishSuggestion(made, time.GetUtcNow());
        await SaveAndPublishAsync(item, cancellationToken);
    }

    /// <inheritdoc />
    public Task ReprocessAsync(Item item, CancellationToken cancellationToken) => reprocessor.RunAsync(item, cancellationToken);

    private async Task RunAsync(Item item, CancellationToken ct)
    {
        Publish(item);

        if (await items.GetGistAsync(item.Id, ct) is not null)
        {
            // Interrupted after its gist was stored: only the suggestion or the tags are missing (003 research R10).
            item.BeginSummarising(time.GetUtcNow());
            await SaveAndPublishAsync(item, ct);
            await FinishAsync(item, ct);
            return;
        }

        var fetched = await captions.FetchAsync(YouTubeVideoId.FromValue(item.VideoId), ct);
        if (fetched.Content is not { } content)
        {
            if (fetched.FailedVideo is { } known)
            {
                item.SetVideoDetails(known, time.GetUtcNow());
            }

            await FailAsync(item, fetched.Failure!.Code, fetched.Failure.Message, ct);
            return;
        }

        item.SetVideoDetails(content.Details, time.GetUtcNow());
        await SaveAndPublishAsync(item, ct);

        var transcript = Transcript.Create(item.Id, content.Language, content.Kind, content.Segments);
        if (transcript.SpokenWordCount < settings.MinimumSpokenWords)
        {
            await FailAsync(item, FailureCode.InsufficientSpeech, FailureMessages.For(FailureCode.InsufficientSpeech), ct);
            return;
        }

        await items.SaveTranscriptAsync(transcript, ct);
        item.BeginSummarising(time.GetUtcNow());
        await SaveAndPublishAsync(item, ct);

        var result = await pipeline.RunAsync(new GistInput(item.Id, content.Details, content.Language, content.Kind, content.Segments), ct);
        if (result.Gist is not { } gist)
        {
            await FailAsync(item, result.FailureCode!.Value, result.FailureMessage!, ct);
            return;
        }

        await items.SaveGistAsync(gist, ct);
        await FinishAsync(item, ct);
    }

    private async Task FinishAsync(Item item, CancellationToken ct)
    {
        // After an interruption one or both may be there already, and only what is missing is made.
        var suggested = await taste.GetSuggestionAsync(item.Id, ct) is not null || await suggestions.MakeAsync(item, ct);
        await tags.MakeAsync(item, ct);

        // Only now: had this attempt failed, the kept rating would still have the gist it was given on (003 research R9).
        await taste.AdoptKeptRatingAsync(item.Id, item.VideoId, ct);
        item.Complete(time.GetUtcNow(), suggested);
        await SaveAndPublishAsync(item, ct);
    }

    /// <summary>A temporary failure waits and tries again, up to the automatic limit; anything else is shown as failed.</summary>
    private async Task FailAsync(Item item, FailureCode code, string? message, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (RetryPolicy.ShouldRetryAutomatically(item, code))
        {
            var delay = RetryPolicy.DelayAfter(item.Attempts);
            logger.LogWarning("Item {ItemId} hit {FailureCode}; trying again in {Delay}", item.Id, code.ToWireName(), delay);
            item.ScheduleAutomaticRetry(now + delay, now);
        }
        else
        {
            item.Fail(code, string.IsNullOrWhiteSpace(message) ? FailureMessages.For(code) : message, now);
        }

        await SaveAndPublishAsync(item, ct);
    }

    private async Task SaveAndPublishAsync(Item item, CancellationToken ct)
    {
        await items.UpdateAsync(item, ct);
        Publish(item);
    }

    private void Publish(Item item) => events.Publish(new ItemChange(item.Id, ItemChangeKind.Updated));
}
