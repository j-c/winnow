using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Items;

/// <param name="MinimumSpokenWords">Fewer words of actual speech than this fails the item (sound tags do not count).</param>
public sealed record ItemProcessorSettings(int MinimumSpokenWords);

/// <summary>
/// Runs one claimed item to its end: fetch captions, check there is something to summarise, make the gist, store it.
/// Each committed state change is published so open pages update (research R6). Only captions and video details
/// ever reach the model (FR-020).
/// </summary>
public sealed class ItemProcessor(
    IItemRepository items,
    ICaptionSource captions,
    GistPipeline pipeline,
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
            logger.LogError(ex, "Item {ItemId} failed unexpectedly", item.Id);
            await FailAsync(item, FailureCode.InternalError, "Something went wrong while processing this video.", CancellationToken.None);
        }
    }

    private async Task RunAsync(Item item, CancellationToken ct)
    {
        Publish(item);

        var fetched = await captions.FetchAsync(YouTubeVideoId.FromValue(item.VideoId), ct);
        if (fetched.Content is not { } content)
        {
            await FailAsync(item, fetched.Failure!.Code, fetched.Failure.Message, ct);
            return;
        }

        item.SetVideoDetails(content.Details, time.GetUtcNow());
        await SaveAndPublishAsync(item, ct);

        var transcript = Transcript.Create(item.Id, content.Language, content.Kind, content.Segments);
        if (transcript.SpokenWordCount < settings.MinimumSpokenWords)
        {
            await FailAsync(item, FailureCode.InsufficientSpeech, "This video has too little speech to summarise.", ct);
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
        item.Complete(time.GetUtcNow());
        await SaveAndPublishAsync(item, ct);
    }

    private async Task FailAsync(Item item, FailureCode code, string message, CancellationToken ct)
    {
        item.Fail(code, message, time.GetUtcNow());
        await SaveAndPublishAsync(item, ct);
    }

    private async Task SaveAndPublishAsync(Item item, CancellationToken ct)
    {
        await items.UpdateAsync(item, ct);
        Publish(item);
    }

    private void Publish(Item item) => events.Publish(new ItemChange(item.Id, ItemChangeKind.Updated));
}
