using System.Text.RegularExpressions;

namespace Winnow.Core.Items;

/// <summary>
/// The canonical 11-character YouTube video ID. Every supported URL form (watch, short link,
/// mobile, Shorts, embed, live) parses to the same value; tracking, playlist and start-time
/// parameters are ignored (FR-002).
/// </summary>
public readonly partial record struct YouTubeVideoId
{
    private const int MaxInputLength = 2048;

    private static readonly HashSet<string> WatchHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com",
    };

    private static readonly HashSet<string> EmbedOnlyHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube-nocookie.com", "www.youtube-nocookie.com",
    };

    private static readonly HashSet<string> ShortLinkHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtu.be", "www.youtu.be",
    };

    private static readonly string[] IdPathPrefixes = ["shorts", "embed", "live", "v"];

    private YouTubeVideoId(string value)
    {
        Value = value;
    }

       public string? Value { get; }

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex IdPattern();

    public static YouTubeVideoId FromValue(string videoId)
    {
        if (!IdPattern().IsMatch(videoId))
        {
            throw new ArgumentException("A YouTube video ID is exactly 11 letters, digits, '-' or '_'.", nameof(videoId));
        }

        return new YouTubeVideoId(videoId);
    }

    public static bool TryParse(string? input, out YouTubeVideoId id)
    {
        id = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var candidate = input.Trim();
        if (candidate.Length > MaxInputLength)
        {
            return false;
        }

        if (!candidate.Contains("://", StringComparison.Ordinal))
        {
            candidate = "https://" + candidate;
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var raw = ExtractId(uri, segments);
        if (raw is null || !IdPattern().IsMatch(raw))
        {
            return false;
        }

        id = new YouTubeVideoId(raw);
        return true;
    }

    public string WatchUrl(int? startSeconds = null) =>
        $"https://www.youtube.com/watch?v={Value}" + (startSeconds is { } t ? $"&t={t}s" : string.Empty);

    /// <summary>YouTube's own 16:9 picture for the video. The address follows from the ID, so it needs no lookup.</summary>
    public string ThumbnailUrl() => $"https://i.ytimg.com/vi/{Value}/mqdefault.jpg";

    public override string ToString() => Value ?? string.Empty;

    private static string? ExtractId(Uri uri, string[] segments)
    {
        var host = uri.Host;
        if (ShortLinkHosts.Contains(host))
        {
            return segments.Length >= 1 ? segments[0] : null;
        }

        if (EmbedOnlyHosts.Contains(host))
        {
            return segments is ["embed", var embedId, ..] ? embedId : null;
        }

        if (!WatchHosts.Contains(host) || segments.Length == 0)
        {
            return null;
        }

        if (segments[0] == "watch")
        {
            return QueryValue(uri.Query, "v");
        }

        return IdPathPrefixes.Contains(segments[0]) && segments.Length >= 2 ? segments[1] : null;
    }

    private static string? QueryValue(string query, string name)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=', StringComparison.Ordinal);
            if (eq > 0 && pair[..eq] == name)
            {
                return Uri.UnescapeDataString(pair[(eq + 1)..]);
            }
        }

        return null;
    }
}
