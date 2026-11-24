namespace Winnow.Core.Items;

/// <summary>An item for this video already exists (the unique index on <c>Item.VideoId</c>); raised when two submissions race.</summary>
public sealed class DuplicateItemException(string videoId) : Exception($"An item for video {videoId} already exists.")
{
    public string VideoId { get; } = videoId;
}
