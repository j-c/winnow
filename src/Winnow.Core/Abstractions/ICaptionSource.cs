using Winnow.Core.Items;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Abstractions;

/// <summary>Fetches a video's details and existing captions (FR-010). Never transcribes audio.</summary>
public interface ICaptionSource
{
    Task<CaptionResult> FetchAsync(YouTubeVideoId video, CancellationToken cancellationToken);
}

public sealed record CaptionContent(
    VideoDetails Details,
    string Language,
    TranscriptKind Kind,
    IReadOnlyList<TranscriptSegment> Segments);

public sealed record CaptionFailure(FailureCode Code, string Message);

public sealed record CaptionResult
{
    public CaptionContent? Content { get; private init; }

    public CaptionFailure? Failure { get; private init; }

    /// <summary>What is known about a video whose captions could not be used, so it can still be recognised.</summary>
    public VideoDetails? FailedVideo { get; init; }

    public bool IsSuccess => Content is not null;

    public static CaptionResult Success(CaptionContent content) => new() { Content = content };

    public static CaptionResult Failed(FailureCode code, string message) => new() { Failure = new CaptionFailure(code, message) };
}
