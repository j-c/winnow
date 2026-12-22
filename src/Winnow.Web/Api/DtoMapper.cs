using Winnow.Core.Items;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Api;

/// <summary>Maps domain objects to the API's JSON shapes, with the contract's snake_case names for enumerations.</summary>
public static class DtoMapper
{
    public static string Wire(this ItemStatus status) => status switch
    {
        ItemStatus.Queued => "queued",
        ItemStatus.FetchingCaptions => "fetching_captions",
        ItemStatus.Summarising => "summarising",
        ItemStatus.Done => "done",
        _ => "failed",
    };

    public static string Wire(this Core.Gists.Verdict verdict) => verdict switch
    {
        Core.Gists.Verdict.Watch => "watch",
        Core.Gists.Verdict.Skim => "skim",
        _ => "skip",
    };

    public static string Wire(this SuggestionState state) => state switch
    {
        SuggestionState.Ready => "ready",
        SuggestionState.Pending => "pending",
        _ => "failed",
    };

    public static string Wire(this Core.Transcripts.TranscriptKind kind) => kind == Core.Transcripts.TranscriptKind.Human ? "human" : "auto_generated";

    public static ItemSummary ToSummary(this Item item, Core.Taste.Suggestion? suggestion = null) => new(
        item.Id,
        item.Status.Wire(),
        item.ToVideo(),
        suggestion?.Verdict.Wire(),
        suggestion?.CloseCall ?? false,
        item.Status == ItemStatus.Failed && item.FailureCode is { } code
            ? new Failure(code.ToWireName(), item.FailureMessage ?? FailureMessages.For(code), item.Retryable)
            : null,
        item.CreatedAt,
        item.CompletedAt);

    public static ItemDetail ToDetail(this Item item, Core.Gists.Gist? gist, Core.Transcripts.Transcript? transcript, Core.Taste.Suggestion? suggestion)
    {
        var summary = item.ToSummary(suggestion);
        return new ItemDetail(
            summary.Id, summary.Status, summary.Video, summary.Verdict, summary.CloseCall, summary.Failure, summary.CreatedAt, summary.CompletedAt,
            gist is null || item.Status != ItemStatus.Done ? null : gist.ToDto(item, transcript, suggestion));
    }

    public static Video ToVideo(this Item item)
    {
        var video = YouTubeVideoId.FromValue(item.VideoId);
        return new Video(item.VideoId, video.WatchUrl(), item.Title, item.ChannelName, item.ChannelUrl, item.DurationSeconds, item.ThumbnailUrl ?? video.ThumbnailUrl(), item.PublishedAt);
    }

    public static Suggestion ToDto(this Core.Taste.Suggestion suggestion) => new(
        suggestion.Id,
        suggestion.Verdict.Wire(),
        suggestion.Reason,
        suggestion.CloseCall,
        suggestion.WithAdditions,
        suggestion.Provider,
        suggestion.Model,
        suggestion.CreatedAt);

    public static Gist ToDto(this Core.Gists.Gist gist, Item item, Core.Transcripts.Transcript? transcript, Core.Taste.Suggestion? suggestion)
    {
        var video = YouTubeVideoId.FromValue(item.VideoId);
        return new Gist(
            gist.Language,
            gist.Tldr,
            [.. gist.KeyPoints.Select(k => new KeyPoint(k.Text, k.StartSeconds, k.VideoUrl(video), k.Quote, suggestion?.MarksKeyPoint(k.Ordinal) ?? false))],
            suggestion?.ToDto(),
            item.SuggestionState.Wire(),
            gist.Audience,
            gist.Completeness == Core.Gists.Completeness.Full ? "full" : "partial",
            [.. gist.UncoveredRanges.Select(r => new UncoveredRange(r.StartSeconds, r.EndSeconds))],
            new Captions(transcript?.Language ?? gist.Language, (transcript?.Kind ?? Core.Transcripts.TranscriptKind.Human).Wire()),
            gist.Provider,
            gist.Model);
    }

    public static Contracts.Transcript ToDto(this Core.Transcripts.Transcript transcript) => new(
        transcript.Language,
        transcript.Kind.Wire(),
        [.. transcript.Segments.Select(s => new Contracts.TranscriptSegment(s.StartSeconds, s.DurationSeconds, s.Text))]);
}
