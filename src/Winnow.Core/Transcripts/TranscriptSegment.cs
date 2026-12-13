using System.Text.Json.Serialization;

namespace Winnow.Core.Transcripts;

/// <summary>One timed piece of caption text. Stored as JSON with the short names below (data-model.md).</summary>
public sealed record TranscriptSegment(
    [property: JsonPropertyName("start")] double StartSeconds,
    [property: JsonPropertyName("duration")] double DurationSeconds,
    [property: JsonPropertyName("text")] string Text)
{
    [JsonIgnore]
    public double EndSeconds => StartSeconds + DurationSeconds;
}
