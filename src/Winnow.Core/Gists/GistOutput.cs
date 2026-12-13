using System.Text.Json.Serialization;

namespace Winnow.Core.Gists;

/// <summary>Model output for the final gist (contracts/gist-output.schema.json).</summary>
public sealed record GistOutput(
    [property: JsonPropertyName("tldr")] string Tldr,
    [property: JsonPropertyName("keyPoints")] IReadOnlyList<KeyPointOutput> KeyPoints,
    [property: JsonPropertyName("verdict")] string Verdict,
    [property: JsonPropertyName("verdictReason")] string VerdictReason,
    [property: JsonPropertyName("audience")] string Audience);

/// <summary>Model output for one section of a long transcript (Prompts/section-summary.schema.json).</summary>
public sealed record SectionSummaryOutput(
    [property: JsonPropertyName("notes")] string Notes,
    [property: JsonPropertyName("keyPoints")] IReadOnlyList<KeyPointOutput> KeyPoints);

public sealed record KeyPointOutput(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("startSeconds")] int StartSeconds,
    [property: JsonPropertyName("quote")] string? Quote,
    [property: JsonPropertyName("worthJumpingTo")] bool WorthJumpingTo)
{
    public KeyPointDraft ToDraft() => new(Text, StartSeconds, Quote, WorthJumpingTo);
}
