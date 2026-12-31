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
    string? OwnersVerdict,
    bool Watched,
    Failure? Failure,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record ItemDetail(
    string Id,
    string Status,
    Video Video,
    string? Verdict,
    bool CloseCall,
    string? OwnersVerdict,
    bool Watched,
    Failure? Failure,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    Gist? Gist);

public sealed record SubmitResult(bool Duplicate, ItemSummary Item);

public sealed record KeyPoint(string Text, int StartSeconds, string VideoUrl, string? Quote, bool WorthJumpingTo);

/// <summary>A part of the video that the gist does not carry: <c>substance</c> teaches something, <c>filler</c> adds no new point.</summary>
public sealed record Addition(string What, int StartSeconds, string VideoUrl, string Kind, bool WorthJumpingTo);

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
    DateTimeOffset CreatedAt,
    bool TasteChangedSince,
    IReadOnlyList<ConsideredRating> RatingsConsidered,
    int RatingsRemovedSince);

/// <summary>A rating that the model was given for a suggestion.</summary>
/// <param name="ItemId">The gist it belongs to; null when that was deleted.</param>
public sealed record ConsideredRating(string Id, string? ItemId, string? Title, string Verdict);

/// <param name="Watched">Left out: the mark stays as it is.</param>
/// <param name="SuggestionId">The suggestion the client showed; left out: the current one.</param>
public sealed record RateRequest(string? Verdict, IReadOnlyList<string>? Reasons, string? Words, bool? Watched, string? SuggestionId);

/// <param name="Total">How many ratings there are in all, not only on this page.</param>
public sealed record RatingPage(IReadOnlyList<Rating> Ratings, int Total, string? NextCursor);

public sealed record DescribeRequest(string? Text);

/// <summary>The description of what is worth the owner's time.</summary>
/// <param name="DefaultChanged">The default is another one than when the owner wrote theirs.</param>
public sealed record Description(string Text, bool IsDefault, string DefaultText, bool DefaultChanged, DateTimeOffset? UpdatedAt);

/// <summary>Everything about checks of the owner's taste (003 US5).</summary>
/// <param name="Unfinished">The last check, when it was stopped or interrupted.</param>
/// <param name="Latest">The last check that went through.</param>
public sealed record TasteCheckStatus(CheckPlan Plan, RunningCheck? Running, UnfinishedCheck? Unfinished, CheckOutcome? Latest);

/// <param name="ModelCalls">As long as none has to be repeated.</param>
public sealed record CheckPlan(int Gists, int MissingAdditions, int ModelCalls);

public sealed record RunningCheck(DateTimeOffset StartedAt, int Total, int Done);

public sealed record UnfinishedCheck(string State, DateTimeOffset StartedAt, DateTimeOffset? EndedAt, int Total, int Done, int InputTokens, int OutputTokens);

public sealed record CheckOutcome(
    DateTimeOffset FinishedAt,
    string Provider,
    string Model,
    int InputTokens,
    int OutputTokens,
    bool TasteChangedSince,
    bool TooFew,
    int Failed,
    CheckCounts Default,
    CheckCounts Current,
    int WrongSkips,
    int WrongSkipsMarkedClose,
    IReadOnlyList<CheckDifference> Differences);

/// <summary>On how many of how many gists the verdict is the same as the owner's.</summary>
public sealed record CheckCounts(int Agreed, int Of, CountsByVerdict ByVerdict, int WatchedAgreed, int WatchedOf);

public sealed record CountsByVerdict(CheckCount Watch, CheckCount Skim, CheckCount Skip);

public sealed record CheckCount(int Agreed, int Of);

/// <param name="ItemId">Null for a deleted gist.</param>
public sealed record CheckDifference(string RatingId, string? ItemId, string? Title, string VideoUrl, string OwnersVerdict, string Verdict, bool CloseCall);

/// <summary>What Winnow had suggested when the owner rated.</summary>
public sealed record Suggested(string Verdict, string Reason);

/// <param name="ItemId">Null when the gist was deleted and only the rating kept.</param>
/// <param name="Tldr">The TL;DR of the rated gist, which is kept with the rating.</param>
public sealed record Rating(
    string Id,
    string? ItemId,
    string? Title,
    string VideoUrl,
    string? Maker,
    string Tldr,
    string ContentKind,
    int? DurationSeconds,
    string Verdict,
    IReadOnlyList<string> Reasons,
    string? Words,
    bool Watched,
    Suggested? Suggested,
    DateTimeOffset RatedAt);

public sealed record Gist(
    string Language,
    string Tldr,
    IReadOnlyList<KeyPoint> KeyPoints,
    IReadOnlyList<Addition>? Additions,
    Suggestion? Suggestion,
    string SuggestionState,
    Rating? Rating,
    string Audience,
    IReadOnlyList<string> Tags,
    string ReprocessState,
    Failure? ReprocessFailure,
    string Completeness,
    IReadOnlyList<UncoveredRange> UncoveredRanges,
    Captions Captions,
    string Provider,
    string Model,
    DateTimeOffset CreatedAt);

public sealed record TranscriptSegment(double StartSeconds, double DurationSeconds, string Text);

public sealed record Transcript(string Language, string Kind, IReadOnlyList<TranscriptSegment> Segments);

public sealed record ItemPage(IReadOnlyList<ItemSummary> Items, string? NextCursor);

/// <summary>What is searched for (009). Every field can be left out, and without any it is the whole library.</summary>
/// <param name="Item">Only this item: tells whether it fits.</param>
public sealed record ItemSearch(
    string? Words, IReadOnlyList<string?>? Verdicts, IReadOnlyList<string?>? Tags, bool? Untagged, string? Match, string? Item, string? Cursor, int? Limit);

/// <param name="Found">How many there are on all pages together.</param>
/// <param name="Matches">By the ID of the item, for those whose title and channel do not show all of the words.</param>
public sealed record ItemsFound(IReadOnlyList<ItemSummary> Items, string? NextCursor, FoundCount Found, IReadOnlyDictionary<string, FoundMatch> Matches);

/// <param name="In">Where the text is from: tag, summary, keyPoint, quote or watching.</param>
/// <param name="Marks">The words that fit, in their order. No two are in the same place.</param>
public sealed record FoundMatch(string In, string Text, IReadOnlyList<FoundMark> Marks);

/// <summary>Counted in UTF-16 units, as in C# and JavaScript.</summary>
public sealed record FoundMark(int Start, int Length);

public sealed record FoundCount(int Exact, int Similar);

/// <param name="Like">Only tags that fit this.</param>
public sealed record TagSearch(
    string? Words, IReadOnlyList<string?>? Verdicts, IReadOnlyList<string?>? Tags, bool? Untagged, string? Match, string? Like, int? Limit);

/// <param name="Total">How many tags there are, also beyond the limit.</param>
/// <param name="Untagged">How many of the gists have no tag.</param>
public sealed record TagsFound(IReadOnlyList<FoundTag> Tags, int Total, int Untagged);

public sealed record FoundTag(string Name, int Count);

/// <param name="SignedIn">False on a copy without protection, where there is nothing to sign out of.</param>
/// <param name="CsrfToken">What every change made with a session cookie sends as the <c>RequestVerificationToken</c> header.</param>
/// <param name="Version">The version of Winnow, such as <c>v1.2.3</c>. Null for a build that has none.</param>
/// <param name="Commit">The commit that it was built from. Null when it does not run from an image.</param>
public sealed record Session(bool SignedIn, string? CsrfToken, string? Version, string? Commit);

// What the events of the live stream carry, besides ItemSummary.

/// <summary>From this event on, no change is missed.</summary>
/// <param name="InterfaceVersion">Another value than before means that the web interface was updated.</param>
/// <param name="WatchedAfterSeconds">The web interface marks a video as watched when it has played for more than this.</param>
public sealed record Ready(int HeartbeatSeconds, string InterfaceVersion, int WatchedAfterSeconds);

public sealed record DeletedItem(string Id);

/// <param name="Running">Null: no check is running any more.</param>
public sealed record CheckProgress(RunningCheck? Running);

/// <summary>Nothing has changed, but the connection is there.</summary>
public sealed record Alive;

/// <summary>RFC 9457 problem details with a stable <c>code</c> (FR-025). Declared for the OpenAPI document; bodies are written by <c>Problems</c>.</summary>
[ExcludeFromCodeCoverage(Justification = "Never constructed: it only names the problem body in the OpenAPI document. See plan.md Complexity Tracking.")]
public sealed record Problem(string Type, string Title, int Status, string? Detail, string Code);
