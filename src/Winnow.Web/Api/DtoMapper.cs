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

    public static string Wire(this Core.Gists.Verdict verdict) => Core.Taste.WireNames.ToWireName(verdict);

    public static string Wire(this SuggestionState state) => state switch
    {
        SuggestionState.Ready => "ready",
        SuggestionState.Pending => "pending",
        _ => "failed",
    };

    public static string Wire(this ReprocessState state) => state switch
    {
        ReprocessState.None => "none",
        ReprocessState.Pending => "pending",
        _ => "failed",
    };

    public static string Wire(this Core.Transcripts.TranscriptKind kind) => kind == Core.Transcripts.TranscriptKind.Human ? "human" : "auto_generated";

    public static string Wire(this Core.Taste.RatingReason reason) => Core.Taste.WireNames.ToWireName(reason);

    public static ItemSummary ToSummary(this Item item, Core.Taste.Suggestion? suggestion = null, Core.Taste.Rating? rating = null) => new(
        item.Id,
        item.Status.Wire(),
        item.ToVideo(),
        suggestion?.Verdict.Wire(),
        suggestion?.CloseCall ?? false,
        rating?.Verdict.Wire(),
        item.WatchedAt is not null,
        item.Status == ItemStatus.Failed && item.FailureCode is { } code
            ? new Failure(code.ToWireName(), item.FailureMessage ?? FailureMessages.For(code), item.Retryable)
            : null,
        item.CreatedAt,
        item.CompletedAt);

    /// <param name="answered">The suggestion that the rating answers, which may have been replaced since.</param>
    public static ItemDetail ToDetail(
        this Item item, Core.Gists.Gist? gist, Core.Transcripts.Transcript? transcript, Core.Taste.Suggestion? suggestion, Core.Taste.Rating? rating = null, Core.Taste.Suggestion? answered = null,
        Core.Taste.SuggestionBasis? basis = null)
    {
        var summary = item.ToSummary(suggestion, rating);
        return new ItemDetail(
            summary.Id, summary.Status, summary.Video, summary.Verdict, summary.CloseCall, summary.OwnersVerdict, summary.Watched, summary.Failure, summary.CreatedAt, summary.CompletedAt,
            gist is null || item.Status != ItemStatus.Done ? null : gist.ToDto(item, transcript, suggestion, rating?.ToDto(item, gist, answered), basis));
    }

    public static Video ToVideo(this Item item)
    {
        var video = YouTubeVideoId.FromValue(item.VideoId);
        return new Video(item.VideoId, video.WatchUrl(), item.Title, item.ChannelName, item.ChannelUrl, item.DurationSeconds, item.ThumbnailUrl ?? video.ThumbnailUrl(), item.PublishedAt);
    }

    public static Suggestion ToDto(this Core.Taste.Suggestion suggestion, Core.Taste.SuggestionBasis? basis) => new(
        suggestion.Id,
        suggestion.Verdict.Wire(),
        suggestion.Reason,
        suggestion.CloseCall,
        suggestion.WithAdditions,
        suggestion.Provider,
        suggestion.Model,
        suggestion.CreatedAt,
        basis?.TasteChangedSince ?? false,
        [.. (basis?.Considered ?? []).Select(r => new ConsideredRating(r.Rating.Id, r.Item.RemovedAt is null ? r.Item.Id : null, r.Item.Title, r.Rating.Verdict.Wire()))],
        basis?.RemovedSince ?? 0);

    public static Rating ToDto(this Core.Taste.RatedItem rated) => rated.Rating.ToDto(rated.Item, rated.Gist, rated.Answered);

    /// <param name="answered">The suggestion that the rating answers, which may have been replaced since.</param>
    public static Rating ToDto(this Core.Taste.Rating rating, Item item, Core.Gists.Gist gist, Core.Taste.Suggestion? answered) => new(
        rating.Id,
        item.RemovedAt is null ? item.Id : null,
        item.Title,
        YouTubeVideoId.FromValue(item.VideoId).WatchUrl(),
        item.ChannelName,
        gist.Tldr,
        item.ContentKind,
        item.DurationSeconds,
        rating.Verdict.Wire(),
        [.. rating.Reasons.Select(r => r.Wire())],
        rating.Words,
        item.WatchedAt is not null,
        answered is null ? null : new Suggested(answered.Verdict.Wire(), answered.Reason),
        rating.RatedAt);

    public static TasteCheckStatus ToDto(this TasteCheckView view) => new(
        new CheckPlan(view.Plan.Gists, view.Plan.MissingAdditions, view.Plan.ModelCalls),
        view.Running?.ToRunning(),
        view.Unfinished is { } u
            ? new UnfinishedCheck(u.State == Core.Taste.TasteCheckState.Stopped ? "stopped" : "interrupted", u.StartedAt, u.EndedAt, u.Total, u.Done, u.InputTokens, u.OutputTokens)
            : null,
        view.Latest is { } latest ? ToOutcome(latest) : null);

    public static RunningCheck ToRunning(this Core.Taste.TasteCheck check) => new(check.StartedAt, check.Total, check.Done);

    private static CheckOutcome ToOutcome(FinishedCheck latest) => new(
        latest.Check.EndedAt!.Value,
        latest.Check.Provider,
        latest.Check.Model,
        latest.Check.InputTokens,
        latest.Check.OutputTokens,
        latest.TasteChangedSince,
        latest.Summary.TooFew,
        latest.Summary.Failed,
        ToCounts(latest.Summary.Default),
        ToCounts(latest.Summary.Current),
        latest.Summary.WrongSkips,
        latest.Summary.WrongSkipsMarkedClose,
        [.. latest.Differences.Select(d => new CheckDifference(
            d.Result.RatingId,
            d.Rated.Item.RemovedAt is null ? d.Rated.Item.Id : null,
            d.Rated.Item.Title,
            YouTubeVideoId.FromValue(d.Rated.Item.VideoId).WatchUrl(),
            d.Result.OwnersVerdict.Wire(),
            d.Result.CurrentVerdict!.Value.Wire(),
            d.Result.CurrentCloseCall))]);

    private static CheckCounts ToCounts(Core.Taste.AgreementWithOwner counts)
    {
        return new CheckCounts(
            counts.Total.Agreed,
            counts.Total.Of,
            new CountsByVerdict(Of(Core.Gists.Verdict.Watch), Of(Core.Gists.Verdict.Skim), Of(Core.Gists.Verdict.Skip)),
            counts.Watched.Agreed,
            counts.Watched.Of);

        CheckCount Of(Core.Gists.Verdict verdict) => new(counts.ByVerdict[verdict].Agreed, counts.ByVerdict[verdict].Of);
    }

    public static Gist ToDto(this Core.Gists.Gist gist, Item item, Core.Transcripts.Transcript? transcript, Core.Taste.Suggestion? suggestion, Rating? rating = null,
        Core.Taste.SuggestionBasis? basis = null)
    {
        var video = YouTubeVideoId.FromValue(item.VideoId);
        return new Gist(
            gist.Language,
            gist.Tldr,
            [.. gist.KeyPoints.Select(k => new KeyPoint(k.Text, k.StartSeconds, k.VideoUrl(video), k.Quote, suggestion?.MarksKeyPoint(k.Ordinal) ?? false))],
            gist.Additions is null ? null : [.. gist.Additions.Select((a, i) => new Addition(
                a.What, a.StartSeconds, video.WatchUrl(a.StartSeconds), Core.Taste.WireNames.ToWireName(a.Kind), suggestion?.MarksAddition(i + 1) ?? false))],
            suggestion?.ToDto(basis),
            item.SuggestionState.Wire(),
            rating,
            gist.Audience,
            [.. gist.Tags.Select(t => t.Name)],
            item.ReprocessState.Wire(),
            item.ReprocessFailure is { } code ? new Failure(code.ToWireName(), FailureMessages.For(code), code.IsRetryable()) : null,
            gist.Completeness == Core.Gists.Completeness.Full ? "full" : "partial",
            [.. gist.UncoveredRanges.Select(r => new UncoveredRange(r.StartSeconds, r.EndSeconds))],
            new Captions(transcript?.Language ?? gist.Language, (transcript?.Kind ?? Core.Transcripts.TranscriptKind.Human).Wire()),
            gist.Provider,
            gist.Model,
            gist.CreatedAt);
    }

    public static Contracts.Transcript ToDto(this Core.Transcripts.Transcript transcript) => new(
        transcript.Language,
        transcript.Kind.Wire(),
        [.. transcript.Segments.Select(s => new Contracts.TranscriptSegment(s.StartSeconds, s.DurationSeconds, s.Text))]);
}
