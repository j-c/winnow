using System.Text.Json;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.YouTube;

namespace Winnow.TestSupport;

/// <summary>Builds caption results from the recorded fixtures in <c>tests/Fixtures/youtube</c>.</summary>
public static class FixtureCaptions
{
    public static CaptionContent Load(string videoId, string trackKey, TranscriptKind kind, string language, string? folder = null)
    {
        folder ??= RepoPaths.YouTubeFixtures;
        var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, videoId + ".info.json"))).RootElement;
        string? Text(string name) => info.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        int? duration = info.TryGetProperty("duration", out var d) ? (int)Math.Round(d.ValueKind == JsonValueKind.Number ? d.GetDouble() : double.Parse(d.GetString()!, System.Globalization.CultureInfo.InvariantCulture)) : null;
        var details = new VideoDetails(Text("title"), Text("channel"), Text("channel_url"), duration, Text("thumbnail"),
            DateOnly.TryParseExact(Text("upload_date"), "yyyyMMdd", out var date) ? date : null);
        var segments = Json3CaptionParser.Parse(File.ReadAllText(Path.Combine(folder, $"{videoId}.{trackKey}.json3")));
        return new CaptionContent(details, language, kind, segments);
    }

    public static FakeCaptionSource ForFixture(this FakeCaptionSource source, string videoId, string trackKey, TranscriptKind kind, string language) =>
        source.For(videoId, CaptionResult.Success(Load(videoId, trackKey, kind, language)));
}
