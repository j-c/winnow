using System.Reflection;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;

namespace Winnow.TestSupport;

/// <summary>Builds rated items for tests of the logic that reads them. In the app they come from the database.</summary>
public static class RatedItems
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    public static Item FinishedItem(string id, string? channel = "A channel", string? channelUrl = null, int? seconds = 600, bool watched = false, string? title = null)
    {
        var item = Item.Create(id, YouTubeVideoId.FromValue(id.Length >= 11 ? id[^11..] : id.PadRight(11, 'x')), "https://youtu.be/" + id, T0);
        item.Claim("w", T0.AddMinutes(5), T0);
        item.SetVideoDetails(new VideoDetails(title ?? "Title of " + id, channel, channelUrl, seconds, null, null), T0);
        item.BeginSummarising(T0);
        item.Complete(T0);
        if (watched)
        {
            MarkWatched(item, T0);
        }

        return item;
    }

    /// <summary>As when the item was deleted and its rating kept.</summary>
    public static void MarkRemoved(Item item, DateTimeOffset at) =>
        typeof(Item).GetProperty(nameof(Item.RemovedAt), BindingFlags.Public | BindingFlags.Instance)!.SetValue(item, at);

    /// <summary>In the app only the database writes this mark.</summary>
    public static void MarkWatched(Item item, DateTimeOffset at) =>
        typeof(Item).GetProperty(nameof(Item.WatchedAt), BindingFlags.Public | BindingFlags.Instance)!.SetValue(item, at);

    /// <param name="day">Later days are newer ratings.</param>
    public static RatedItem Rated(
        string id,
        Verdict verdict = Verdict.Skip,
        int day = 0,
        string? channel = "A channel",
        string? channelUrl = null,
        int? seconds = 600,
        bool watched = false,
        string tldr = "What it was about.",
        IReadOnlyList<Addition>? additions = null,
        IReadOnlyList<RatingReason>? reasons = null,
        string? words = null,
        Verdict? suggested = Verdict.Watch,
        IReadOnlyList<TimeRange>? missing = null)
    {
        var item = FinishedItem(id, channel, channelUrl, seconds, watched);
        var gist = Gist.Create(id, "en", tldr, "Anyone.", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], missing ?? [], additions, "p", "m", T0, null);
        var answered = suggested is { } s
            ? Suggestion.Create("s-" + id, id, new VerdictDraft(s, "reason", false, s == Verdict.Skim ? [new(JumpTarget.KeyPoint, 1)] : [], "p", "m"), "hash", [], T0)
            : null;
        var rating = Rating.Create("r-" + id, id, verdict, answered?.Id, T0.AddDays(day));
        rating.Explain(reasons ?? [], words);
        return new RatedItem(rating, item, gist, answered);
    }
}
