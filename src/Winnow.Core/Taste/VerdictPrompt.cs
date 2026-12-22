using System.Globalization;
using System.Text;
using Winnow.Core.Gists;

namespace Winnow.Core.Taste;

/// <summary>
/// What the verdict step is given (specs/003-owner-taste/contracts/prompts.md): the finished gist and the taste description, and never
/// the captions, the title or the maker of the item being judged (003 FR-013, FR-014).
/// </summary>
public static class VerdictPrompt
{
    /// <param name="taste">The owner's part of the instructions. It is put between tags that it cannot close.</param>
    public static string System(string taste, string gistLanguage) =>
        PromptTemplates.Fill(
            PromptTemplates.Load(PromptTemplates.VerdictSystem),
            new Dictionary<string, string>
            {
                ["gist_language"] = LanguageNames.For(gistLanguage),
                ["taste"] = WithoutTags(taste).Trim(),
                ["ratings_rule"] = string.Empty,
            });

    public static string User(Gist gist, int? durationSeconds)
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
        < 90 => "1 minute",
        { } s => string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(s / 60d)} minutes"),
    };

    private static string Uncovered(IReadOnlyList<TimeRange> ranges) =>
        ranges.Count == 0
            ? "none"
            : string.Join(", ", ranges.Select(r => string.Create(CultureInfo.InvariantCulture, $"{r.StartSeconds}s to {r.EndSeconds}s")));

    private static string WithoutTags(string text) =>
        text.Replace("<taste>", string.Empty, StringComparison.OrdinalIgnoreCase).Replace("</taste>", string.Empty, StringComparison.OrdinalIgnoreCase);
}
