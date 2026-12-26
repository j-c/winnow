using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Tags;
using Winnow.Core.Taste;

namespace Winnow.Core.Items;

/// <summary>
/// Makes a whole gist again from what is stored: the captions and the details of the video (005 FR-019 to FR-022a). Gist, suggestion and tags
/// are only stored when all are there, together and in place of the old ones, so that whatever goes wrong leaves the old gist as it was.
/// </summary>
public sealed class Reprocessor(
    IItemRepository items,
    ITasteRepository taste,
    GistPipeline pipeline,
    SuggestionService suggestions,
    TagService tags,
    IItemEvents events,
    TimeProvider time,
    ILogger<Reprocessor> logger)
{
    /// <summary>Expects an item that the queue has just claimed for this (<see cref="Item.IsReprocessing"/>).</summary>
    public async Task RunAsync(Item item, CancellationToken cancellationToken)
    {
        // Nothing to publish yet: open pages have shown that it is being made again since it was asked for.
        var worker = item.LeaseOwner!;
        FailureCode? failure;
        try
        {
            failure = await MakeAsync(item, worker, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Reprocessing item {ItemId} failed unexpectedly", item.Id);
            failure = FailureCode.InternalError;
        }

        if (failure is { } code)
        {
            await FailAsync(item.Id, worker, code);
        }
    }

    /// <returns>Why there is no new gist; null when there is one, or when nobody wants it any more.</returns>
    private async Task<FailureCode?> MakeAsync(Item item, string worker, CancellationToken ct)
    {
        if (await items.GetGistAsync(item.Id, ct) is not { } old || await items.GetTranscriptAsync(item.Id, ct) is not { } captions)
        {
            return FailureCode.InternalError;
        }

        var details = new VideoDetails(item.Title, item.ChannelName, item.ChannelUrl, item.DurationSeconds, item.ThumbnailUrl, item.PublishedAt);
        var result = await pipeline.RunAsync(new GistInput(item.Id, details, captions.Language, captions.Kind, captions.Segments), ct);
        if (result.Gist is not { } gist)
        {
            return result.FailureCode;
        }

        // The old suggestion names places of the old gist, so there is no new gist without a new one (FR-022).
        var proposed = await suggestions.ProposeAsync(item, gist, ct);
        if (proposed.Suggestion is not { } suggestion)
        {
            return GistPipeline.CodeOf(proposed.Error!);
        }

        // The old tags are about the same video, so they are better than none.
        var names = await tags.ProposeAsync(item, gist, ct);
        gist.SetTags(names.Count > 0 ? names : [.. old.Tags.Select(t => t.Name)]);

        await taste.KeepTasteTextAsync(proposed.Taste!, ct);
        item.FinishReprocessing(time.GetUtcNow());
        if (await items.ReplaceGistAsync(item, worker, gist, suggestion, ct))
        {
            events.Publish(new ItemChange(item.Id, ItemChangeKind.Updated));
        }
        else
        {
            LogDiscarded(item.Id);
        }

        return null;
    }

    /// <summary>A temporary failure waits and tries again, like that of a new item; anything else is shown, with the old gist.</summary>
    private async Task FailAsync(string itemId, string worker, FailureCode code)
    {
        // Read again: it can be deleted or held by somebody else, and the copy of this run can be ahead of what is stored.
        if (await items.GetAsync(itemId, CancellationToken.None) is not { IsReprocessing: true } item || item.LeaseOwner != worker)
        {
            LogDiscarded(itemId);
            return;
        }

        var now = time.GetUtcNow();
        var again = RetryPolicy.ShouldReprocessAgain(item, code);
        logger.LogWarning("Item {ItemId} could not be reprocessed: {FailureCode}. Another try follows: {Again}", itemId, code.ToWireName(), again);
        if (again)
        {
            item.ReprocessLater(now + RetryPolicy.DelayAfter(item.ReprocessAttempts), now);
        }
        else
        {
            item.FailReprocessing(code, now);
        }

        if (await items.SaveReprocessingAsync(item, worker, CancellationToken.None) && !again)
        {
            events.Publish(new ItemChange(itemId, ItemChangeKind.Updated));
        }
    }

    private void LogDiscarded(string itemId) => logger.LogInformation("Item {ItemId} was deleted or taken over while it was reprocessed; the result is discarded", itemId);
}
