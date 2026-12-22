using System.Globalization;
using System.Text;
using Winnow.Core.Gists;

namespace Winnow.Core.Taste;

/// <summary>
/// What the verdict step is given (specs/003-owner-taste/contracts/prompts.md): the finished gist, the taste description and the owner's earlier
/// ratings, and never the captions, the title or the maker of the item being judged (003 FR-013, FR-014).
/// </summary>
public static class VerdictPrompt
{
    /// <summary>However much the owner writes, a rating takes one short line: 30 of them have to stay small (003 research R4).</summary>
    public const int MaxLineLength = 190;

    private const int MaxWords = 100;
    private const int MaxMaker = 30;
    private const int UsualExcerpt = 60;

    private const string RatingsRule = "\n\nBefore the gist you see how this person rated earlier videos, newest first: their verdict, what had been suggested, their "
        + "reason, and \"watched\" if they had seen it. Look for what the rated videos have in common with this one: the sort of video, how much of it is filler, "
        + "what it offers. When similar videos were rated the same way, follow the ratings, even against the description. \"Watched\" ratings count for more, "
        + "then newer ones.";

    /// <param name="taste">The owner's part of the instructions. It is put between tags that it cannot close.</param>
    public static string System(string taste, string gistLanguage, bool withRatings) =>
        PromptTemplates.Fill(
            PromptTemplates.Load(PromptTemplates.VerdictSystem),
            new Dictionary<string, string>
            {
                ["gist_language"] = LanguageNames.For(gistLanguage),
                ["taste"] = WithoutTags(taste).Trim(),
                ["ratings_rule"] = withRatings ? RatingsRule : string.Empty,
            });

    /// <param name="ratings">Newest first.</param>
    public static string User(Gist gist, int? durationSeconds, IReadOnlyList<RatedItem> ratings) =>
        ratings.Count == 0
            ? Describe(gist, durationSeconds)
            : $"Ratings:\n{string.Join('\n', ratings.Select(Line))}\n\nThe gist to judge:\n{Describe(gist, durationSeconds)}";

    /// <summary>One rating as an example: what the owner said, and enough of the item to recognise the sort of thing it was.</summary>
    public static string Line(RatedItem rated)
    {
        var (rating, item, gist, answered) = rated;
        var remarks = rating.Reasons.Select(Reason).ToList();
        if (item.WatchedAt is not null)
        {
            remarks.Add("watched");
        }

        string Head() => string.Concat(
            $"- {Name(rating.Verdict)}",
            remarks.Count == 0 ? string.Empty : $" ({string.Join("; ", remarks)})",
            answered is null ? string.Empty : $", suggested {Name(answered.Verdict)}",
            ": ",
            item.ChannelName is null ? string.Empty : Cut(item.ChannelName, MaxMaker) + ", ",
            item.DurationSeconds is null ? "length unknown" : string.Create(CultureInfo.InvariantCulture, $"{WholeMinutes(item.DurationSeconds.Value)} min"),
            TimeShares.Of(gist, item.DurationSeconds) is { } shares ? string.Create(CultureInfo.InvariantCulture, $", {shares.Filler}% filler. ") : ". ");

        var room = MaxLineLength - Head().Length - UsualExcerpt - 4;
        if (rating.Words is not null && room > 10)
        {
            remarks.Insert(rating.Reasons.Count, $"\"{Cut(rating.Words, Math.Min(MaxWords, room))}\"");
        }

        var head = Head();
        return head + Cut(gist.Tldr, MaxLineLength - head.Length);
    }

    private static string Name(Verdict verdict) => verdict switch
    {
        Verdict.Watch => "watch",
        Verdict.Skim => "skim",
        _ => "skip",
    };

    private static string Reason(RatingReason reason) => reason switch
    {
        RatingReason.GistWasEnough => "the gist was enough",
        RatingReason.NeededTheDetail => "needed the detail",
        RatingReason.NotMyInterest => "not my interest",
        _ => "entertainment only",
    };

    /// <summary>At most this many characters on one line, cut between words where there is one.</summary>
    private static string Cut(string text, int length)
    {
        var line = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (line.Length <= length)
        {
            return line;
        }

        var cut = line[..(length - 1)];
        var space = cut.LastIndexOf(' ');
        return (space > length / 2 ? cut[..space] : cut).TrimEnd(' ', ',', '.') + "…";
    }

    private static string Describe(Gist gist, int? durationSeconds)
    {
        var additions = gist.Additions
            ?? throw new ArgumentException("A verdict needs to know what watching adds; write the additions first.", nameof(gist));
        var text = new StringBuilder();
        text.Append("Kind of content: video\n");
        text.Append("Time it takes: ").Append(Minutes(durationSeconds)).Append('\n');
        text.Append("Parts the gist does not cover: ").Append(Uncovered(gist.UncoveredRanges)).Append('\n');
        text.Append("TL;DR: ").Append(gist.Tldr).Append("\nKey points:\n");
        foreach (var point in gist.KeyPoints)
        {
            text.Append(CultureInfo.InvariantCulture, $"K{point.Ordinal} [{point.StartSeconds}s] {point.Text}\n");
        }

        text.Append("Who it is for: ").Append(gist.Audience).Append("\nWhat watching adds:\n");
        if (additions.Count == 0)
        {
            return text.Append("nothing").ToString();
        }

        if (TimeShares.Of(gist, durationSeconds) is { } shares)
        {
            text.Append(
                CultureInfo.InvariantCulture,
                $"By time, roughly {shares.KeyPoints}% of the video is carried by the key points, {shares.Substance}% is substance beyond the gist and {shares.Filler}% is filler.\n");
        }

        for (var i = 0; i < additions.Count; i++)
        {
            var kind = additions[i].Kind == AdditionKind.Substance ? "substance" : "filler";
            text.Append(CultureInfo.InvariantCulture, $"A{i + 1} [{additions[i].StartSeconds}s] {kind}: {additions[i].What}\n");
        }

        return text.ToString().TrimEnd('\n');
    }

    private static string Minutes(int? seconds) => seconds switch
    {
        null => "unknown",
        { } s when WholeMinutes(s) == 1 => "1 minute",
        { } s => string.Create(CultureInfo.InvariantCulture, $"{WholeMinutes(s)} minutes"),
    };

    private static int WholeMinutes(int seconds) => Math.Max(1, (int)Math.Round(seconds / 60d, MidpointRounding.AwayFromZero));

    private static string Uncovered(IReadOnlyList<TimeRange> ranges) =>
        ranges.Count == 0
            ? "none"
            : string.Join(", ", ranges.Select(r => string.Create(CultureInfo.InvariantCulture, $"{r.StartSeconds}s to {r.EndSeconds}s")));

    private static string WithoutTags(string text) =>
        text.Replace("<taste>", string.Empty, StringComparison.OrdinalIgnoreCase).Replace("</taste>", string.Empty, StringComparison.OrdinalIgnoreCase);
}
