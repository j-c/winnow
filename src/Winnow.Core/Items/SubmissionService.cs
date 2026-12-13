using Winnow.Core.Abstractions;

namespace Winnow.Core.Items;

public sealed record SubmissionResult
{
    public Item? Item { get; private init; }

    /// <summary>True when the video was already in the library: the existing item is returned, nothing is queued.</summary>
    public bool Duplicate { get; private init; }

    /// <summary>Set when the text was not a YouTube video link.</summary>
    public string? Error { get; private init; }

    public bool IsValid => Item is not null;

    public static SubmissionResult Created(Item item) => new() { Item = item };

    public static SubmissionResult Existing(Item item) => new() { Item = item, Duplicate = true };

    public static SubmissionResult Invalid(string error) => new() { Error = error };
}

/// <summary>Turns a pasted link into a queued item, or finds the one that already exists (FR-001 – FR-004).</summary>
public sealed class SubmissionService(
    IItemRepository items,
    IIdGenerator ids,
    IProcessingSignal signal,
    IItemEvents events,
    TimeProvider time)
{
    public const int MaxUrlLength = 2048;

    public async Task<SubmissionResult> SubmitAsync(string? url, CancellationToken cancellationToken)
    {
        var trimmed = url?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxUrlLength || !YouTubeVideoId.TryParse(trimmed, out var videoId))
        {
            return SubmissionResult.Invalid("That doesn't look like a YouTube video link.");
        }

        var existing = await items.GetByVideoIdAsync(videoId.ToString(), cancellationToken);
        if (existing is not null)
        {
            return SubmissionResult.Existing(existing);
        }

        var item = Item.Create(ids.NewId(), videoId, trimmed, time.GetUtcNow());
        try
        {
            await items.AddAsync(item, cancellationToken);
        }
        catch (DuplicateItemException)
        {
            // Two submissions of the same video raced; the other one won. Show its item.
            return SubmissionResult.Existing(await items.GetByVideoIdAsync(videoId.ToString(), cancellationToken)
                ?? throw new InvalidOperationException("The duplicate item vanished."));
        }

        // After the commit: wake a worker and tell open pages (research R6).
        signal.Raise();
        events.Publish(new ItemChange(item.Id, ItemChangeKind.Updated));
        return SubmissionResult.Created(item);
    }
}
