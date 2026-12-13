using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.YouTube;

/// <summary>
/// Reads a video's public details and existing captions with <c>yt-dlp</c> (FR-010). Never downloads media:
/// every call passes <c>--skip-download</c>.
/// </summary>
public sealed partial class YtDlpCaptionSource(IOptions<YouTubeOptions> options, ILogger<YtDlpCaptionSource> logger) : ICaptionSource
{
    public async Task<CaptionResult> FetchAsync(YouTubeVideoId video, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds);
        var url = video.WatchUrl();
        string[] common = ["--skip-download", "--no-warnings", "--no-playlist", "--no-progress"];

        try
        {
            var info = await RunAsync(settings.YtDlpPath, [.. common, "--dump-single-json", url], timeout, cancellationToken);
            if (info.ExitCode != 0)
            {
                return Classify(info.StdErr);
            }

            using var document = ParseInfo(info.StdOut);
            var root = document.RootElement;
            var details = ReadDetails(root);
            if (root.TryGetProperty("live_status", out var live) && live.GetString() is "is_upcoming")
            {
                return CaptionResult.Failed(FailureCode.NotYetAvailable, "This video has not been released yet.") with { FailedVideo = details };
            }

            var choice = CaptionTrackSelector.Select(ReadListing(root));
            if (choice is null)
            {
                return CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language.") with { FailedVideo = details };
            }

            var directory = Directory.CreateTempSubdirectory("winnow-captions-");
            try
            {
                var key = Regex.Escape(choice.Key);
                var download = await RunAsync(
                    settings.YtDlpPath,
                    [
                        .. common,
                        choice.Kind == TranscriptKind.Human ? "--write-subs" : "--write-auto-subs",
                        "--sub-langs", $"^{key}$",
                        "--sub-format", "json3",
                        "-o", Path.Combine(directory.FullName, "%(id)s.%(ext)s"),
                        url,
                    ],
                    timeout,
                    cancellationToken);
                if (download.ExitCode != 0)
                {
                    return Classify(download.StdErr) with { FailedVideo = details };
                }

                var file = Directory.EnumerateFiles(directory.FullName, "*.json3").FirstOrDefault();
                if (file is null)
                {
                    return CaptionResult.Failed(FailureCode.InternalError, "yt-dlp did not produce the caption file.") with { FailedVideo = details };
                }

                IReadOnlyList<TranscriptSegment> segments;
                try
                {
                    segments = Json3CaptionParser.Parse(await File.ReadAllTextAsync(file, cancellationToken));
                }
                catch (FormatException ex)
                {
                    return CaptionResult.Failed(FailureCode.InternalError, "The caption file could not be read: " + ex.Message) with { FailedVideo = details };
                }

                return segments.Count == 0
                    ? CaptionResult.Failed(FailureCode.NoCaptions, "The captions contain no text.") with { FailedVideo = details }
                    : CaptionResult.Success(new CaptionContent(details, choice.Language, choice.Kind, segments));
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        }
        catch (TimeoutException)
        {
            return CaptionResult.Failed(FailureCode.InternalError, $"Fetching captions timed out after {settings.TimeoutSeconds} seconds.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FormatException or JsonException)
        {
            logger.LogError(ex, "yt-dlp could not be run or its output was unreadable");
            return CaptionResult.Failed(FailureCode.InternalError, "yt-dlp could not be run: " + ex.Message);
        }
    }

    /// <summary>Maps yt-dlp's error text to a failure code (fixtures: tests/Fixtures/youtube/*.error.txt).</summary>
    internal static CaptionResult Classify(string stderr)
    {
        var text = stderr.Trim();
        if (text.Contains("not a bot", StringComparison.OrdinalIgnoreCase)
            || text.Contains("429", StringComparison.Ordinal)
            || text.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase))
        {
            return CaptionResult.Failed(FailureCode.YouTubeBlocked, "YouTube is temporarily refusing requests from this server.");
        }

        if (text.Contains("Premieres in", StringComparison.OrdinalIgnoreCase)
            || text.Contains("live event will begin", StringComparison.OrdinalIgnoreCase)
            || text.Contains("will begin in", StringComparison.OrdinalIgnoreCase))
        {
            return CaptionResult.Failed(FailureCode.NotYetAvailable, "This video has not been released yet.");
        }

        if (text.Contains("Private video", StringComparison.OrdinalIgnoreCase)
            || text.Contains("unavailable", StringComparison.OrdinalIgnoreCase)
            || text.Contains("removed", StringComparison.OrdinalIgnoreCase)
            || text.Contains("confirm your age", StringComparison.OrdinalIgnoreCase)
            || text.Contains("not made this video available", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Incomplete YouTube ID", StringComparison.OrdinalIgnoreCase))
        {
            return CaptionResult.Failed(FailureCode.VideoUnavailable, "This video is private, removed or not available to this server.");
        }

        return CaptionResult.Failed(FailureCode.InternalError, "yt-dlp failed: " + FirstLine(text));
    }

    private static string FirstLine(string text)
    {
        var line = text.Split('\n', 2)[0].Trim();
        return line.Length > 300 ? line[..300] : line;
    }

    private static JsonDocument ParseInfo(string stdout)
    {
        try
        {
            return JsonDocument.Parse(stdout);
        }
        catch (JsonException ex)
        {
            throw new FormatException("yt-dlp returned output that is not JSON.", ex);
        }
    }

    private static VideoDetails ReadDetails(JsonElement root)
    {
        string? Text(params string[] names)
        {
            foreach (var name in names)
            {
                if (root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()))
                {
                    return v.GetString();
                }
            }

            return null;
        }

        int? duration = null;
        if (root.TryGetProperty("duration", out var d))
        {
            if (d.ValueKind == JsonValueKind.Number && d.TryGetDouble(out var seconds))
            {
                duration = (int)Math.Round(seconds);
            }
            else if (d.ValueKind == JsonValueKind.String && double.TryParse(d.GetString(), CultureInfo.InvariantCulture, out var parsed))
            {
                duration = (int)Math.Round(parsed);
            }
        }

        DateOnly? published = DateOnly.TryParseExact(Text("upload_date"), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
        // yt-dlp adds the current date and time to the "title" of a live stream; "fulltitle" is the plain one.
        return new VideoDetails(Text("fulltitle", "title"), Text("channel", "uploader"), Text("channel_url", "uploader_url"), duration, Text("thumbnail"), published);
    }

    private static CaptionTrackListing ReadListing(JsonElement root)
    {
        static List<CaptionTrackOption> Tracks(JsonElement root, string property)
        {
            var result = new List<CaptionTrackOption>();
            if (root.TryGetProperty(property, out var tracks) && tracks.ValueKind == JsonValueKind.Object)
            {
                foreach (var track in tracks.EnumerateObject())
                {
                    var hasJson3 = track.Value.ValueKind == JsonValueKind.Array
                        && track.Value.EnumerateArray().Any(f => f.TryGetProperty("ext", out var ext) && ext.GetString() == "json3");
                    result.Add(new CaptionTrackOption(track.Name, hasJson3));
                }
            }

            return result;
        }

        var language = root.TryGetProperty("language", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
        return new CaptionTrackListing(language, Tracks(root, "subtitles"), Tracks(root, "automatic_captions"));
    }

    private static async Task<ProcessOutput> RunAsync(string fileName, IEnumerable<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info) ?? throw new System.ComponentModel.Win32Exception("The yt-dlp process did not start.");
        process.StandardInput.Close();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException();
        }

        return new ProcessOutput(process.ExitCode, await stdout, await stderr);
    }

    private sealed record ProcessOutput(int ExitCode, string StdOut, string StdErr);
}
