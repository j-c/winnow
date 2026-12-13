using Winnow.Core.Abstractions;
using Winnow.Core.Items;

namespace Winnow.TestSupport;

/// <summary>
/// Scripted <see cref="ICaptionSource"/> keyed by video ID. Results can be set directly; a fixture-backed
/// variant that serves <c>tests/Fixtures/youtube</c> is added with the real yt-dlp parser (T034).
/// </summary>
public sealed class FakeCaptionSource : ICaptionSource
{
    private readonly Dictionary<string, Func<CaptionResult>> _results = new(StringComparer.Ordinal);
    private readonly List<string> _fetched = [];
    private readonly Lock _gate = new();

    public IReadOnlyList<string> Fetched
    {
        get
        {
            lock (_gate)
            {
                return [.. _fetched];
            }
        }
    }

    public FakeCaptionSource For(string videoId, CaptionResult result) => For(videoId, () => result);

    public FakeCaptionSource For(string videoId, Func<CaptionResult> result)
    {
        lock (_gate)
        {
            _results[videoId] = result;
        }

        return this;
    }

    public Task<CaptionResult> FetchAsync(YouTubeVideoId video, CancellationToken cancellationToken)
    {
        Func<CaptionResult>? result;
        lock (_gate)
        {
            _fetched.Add(video.ToString());
            _results.TryGetValue(video.ToString(), out result);
        }

        if (result is null)
        {
            throw new InvalidOperationException($"FakeCaptionSource has no result for video '{video}'.");
        }

        return Task.FromResult(result());
    }
}
