using System.Text.Json.Serialization;

namespace Winnow.Core.Gists;

/// <summary>Model output for the final gist (contracts/gist-output.schema.json). It has no verdict: that is a step of its own (003 FR-013).</summary>
public sealed record GistOutput(
    [property: JsonPropertyName("tldr")] string Tldr,
    [property: JsonPropertyName("keyPoints")] IReadOnlyList<KeyPointOutput> KeyPoints,
    [property: JsonPropertyName("audience")] string Audience,
    [property: JsonPropertyName("additions")] IReadOnlyList<AdditionOutput> Additions);

/// <summary>Model output for one section of a long transcript (Prompts/section-summary.schema.json).</summary>
public sealed record SectionSummaryOutput(
    [property: JsonPropertyName("notes")] string Notes,
    [property: JsonPropertyName("keyPoints")] IReadOnlyList<KeyPointOutput> KeyPoints,
    [property: JsonPropertyName("additions")] IReadOnlyList<AdditionOutput> Additions);

/// <summary>Model output for the list of an older gist (specs/003-owner-taste/contracts/additions-output.schema.json).</summary>
public sealed record AdditionsOutput(
    [property: JsonPropertyName("additions")] IReadOnlyList<AdditionOutput> Additions);

public sealed record KeyPointOutput(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("startSeconds")] int StartSeconds,
    [property: JsonPropertyName("quote")] string? Quote)
{
    public KeyPointDraft ToDraft() => new(Text, StartSeconds, Quote);
}

/// <param name="Kind"><c>substance</c> or <c>filler</c>; checked by <see cref="FaithfulnessChecker"/>.</param>
public sealed record AdditionOutput(
    [property: JsonPropertyName("startSeconds")] int StartSeconds,
    [property: JsonPropertyName("what")] string What,
    [property: JsonPropertyName("kind")] string Kind);
