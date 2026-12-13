using System.Text.Json;
using System.Text.RegularExpressions;
using Winnow.Core.Transcripts;

namespace Winnow.Infrastructure.YouTube;

/// <summary>Turns a YouTube <c>json3</c> caption file into clean, ordered transcript segments.</summary>
public static partial class Json3CaptionParser
{
    public static IReadOnlyList<TranscriptSegment> Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException("Caption file is not valid JSON.", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("Caption file must be a JSON object.");
            }

            if (!root.TryGetProperty("events", out var events))
            {
                return [];
            }

            if (events.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("Caption 'events' must be an array.");
            }

            var parsed = new List<TranscriptSegment>();
            foreach (var evt in events.EnumerateArray())
            {
                if (ToSegment(evt) is { } segment)
                {
                    parsed.Add(segment);
                }
            }

            return RemoveRepeats([.. parsed.OrderBy(s => s.StartSeconds)]);
        }
    }

    private static TranscriptSegment? ToSegment(JsonElement evt)
    {
        // Window definitions and the like have no segs; newline-only "append" events just break lines.
        if (!evt.TryGetProperty("segs", out var segs) || segs.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var text = string.Concat(segs.EnumerateArray()
            .Select(s => s.TryGetProperty("utf8", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null));
        text = Whitespace().Replace(text, " ").Trim();
        if (text.Length == 0)
        {
            return null;
        }

        var start = evt.TryGetProperty("tStartMs", out var s0) && s0.TryGetDouble(out var ms) ? ms / 1000 : 0;
        var duration = evt.TryGetProperty("dDurationMs", out var d0) && d0.TryGetDouble(out var dms) ? dms / 1000 : 0;
        return new TranscriptSegment(start, duration, text);
    }

    /// <summary>Auto captions can repeat the previous line while it is still on screen; keep one, extended.</summary>
    private static IReadOnlyList<TranscriptSegment> RemoveRepeats(List<TranscriptSegment> segments)
    {
        var result = new List<TranscriptSegment>(segments.Count);
        foreach (var segment in segments)
        {
            if (result.Count > 0 && result[^1].Text == segment.Text && segment.StartSeconds <= result[^1].EndSeconds)
            {
                var previous = result[^1];
                result[^1] = previous with { DurationSeconds = Math.Max(previous.EndSeconds, segment.EndSeconds) - previous.StartSeconds };
            }
            else
            {
                result.Add(segment);
            }
        }

        return result;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
