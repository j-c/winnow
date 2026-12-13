namespace Winnow.Core.Items;

/// <summary>Public details of a video, taken from YouTube while fetching captions (FR-010).</summary>
public sealed record VideoDetails(
    string? Title,
    string? ChannelName,
    string? ChannelUrl,
    int? DurationSeconds,
    string? ThumbnailUrl,
    DateOnly? PublishedAt);
