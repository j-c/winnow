using System.Diagnostics.CodeAnalysis;

namespace Winnow.Web.Api.Contracts;

// The JSON shapes of contracts/openapi.yaml. Names match the contract's schema names, so the generated document and the
// contract can be compared. Enumerations travel as the contract's snake_case strings.

public sealed record SubmitRequest(string? Url);

public sealed record Video(
    string VideoId,
    string Url,
    string? Title,
    string? ChannelName,
    string? ChannelUrl,
    int? DurationSeconds,
    string? ThumbnailUrl,
    DateOnly? PublishedAt);

public sealed record Failure(string Code, string Message, bool Retryable);

public sealed record ItemSummary(
    string Id,
    string Status,
    Video Video,
    string? Verdict,
    bool CloseCall,
    Failure? Failure,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record ItemDetail(
    string Id,
    string Status,
    Video Video,
    string? Verdict,
    bool CloseCall,
    Failure? Failure,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    Gist? Gist);

public sealed record SubmitResult(bool Duplicate, ItemSummary Item);

public sealed record KeyPoint(string Text, int StartSeconds, string VideoUrl, string? Quote, bool WorthJumpingTo);

public sealed record UncoveredRange(int StartSeconds, int EndSeconds);

public sealed record Captions(string Language, string Kind);

/// <summary>Winnow's verdict on a gist, made apart from it (spec 003).</summary>
public sealed record Suggestion(
    string Id,
    string Verdict,
    string Reason,
    bool CloseCall,
    bool WithAdditions,
    string Provider,
    string Model,
    DateTimeOffset CreatedAt);

public sealed record Gist(
    string Language,
    string Tldr,
    IReadOnlyList<KeyPoint> KeyPoints,
    Suggestion? Suggestion,
    string SuggestionState,
    string Audience,
    string Completeness,
    IReadOnlyList<UncoveredRange> UncoveredRanges,
    Captions Captions,
    string Provider,
    string Model);

public sealed record TranscriptSegment(double StartSeconds, double DurationSeconds, string Text);

public sealed record Transcript(string Language, string Kind, IReadOnlyList<TranscriptSegment> Segments);

public sealed record ItemPage(IReadOnlyList<ItemSummary> Items, string? NextCursor);

/// <summary>RFC 9457 problem details with a stable <c>code</c> (FR-025). Declared for the OpenAPI document; bodies are written by <c>Problems</c>.</summary>
[ExcludeFromCodeCoverage(Justification = "Never constructed: it only names the problem body in the OpenAPI document. See plan.md Complexity Tracking.")]
public sealed record Problem(string Type, string Title, int Status, string? Detail, string Code);
