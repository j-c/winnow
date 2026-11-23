using System.Text.Json.Serialization;

namespace Winnow.Core.Gists;

/// <summary>A span of the video, in whole seconds.</summary>
public readonly record struct TimeRange(
    [property: JsonPropertyName("start")] int StartSeconds,
    [property: JsonPropertyName("end")] int EndSeconds)
{
    [JsonIgnore]
    public int LengthSeconds => EndSeconds - StartSeconds;

    public static void Validate(TimeRange range)
    {
        if (range.StartSeconds < 0 || range.EndSeconds <= range.StartSeconds)
        {
            throw new ArgumentException($"Invalid time range {range.StartSeconds}–{range.EndSeconds}.", nameof(range));
        }
    }
}
