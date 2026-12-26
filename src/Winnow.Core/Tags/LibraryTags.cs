using System.Text;
using Winnow.Core.Gists;

namespace Winnow.Core.Tags;

/// <summary>A spelling of a tag, and how many gists have it.</summary>
public sealed record TagCount(string Name, string Key, int Gists);

/// <summary>The tags that other gists have, so that the same subject gets the same tag (005 FR-006).</summary>
public sealed class LibraryTags
{
    /// <summary>
    /// The most tags that the model is shown. With many more it takes some that name only a side remark (specs/005-gist-tags/research.md, R3),
    /// and the call would grow with the library.
    /// </summary>
    public const int MaxShown = 300;

    /// <summary>Words that stand in every text, and say nothing about whether a tag has to do with it.</summary>
    private static readonly HashSet<string> SmallWords = ["a", "an", "and", "as", "at", "by", "for", "from", "in", "of", "on", "or", "the", "to", "with"];

    private readonly Dictionary<string, TagCount> _byKey;

    public LibraryTags(IEnumerable<TagCount> tags) => _byKey = tags.GroupBy(t => t.Key, StringComparer.Ordinal).ToDictionary(
        same => same.Key,
        same => InOrder(same).First() with { Gists = same.Sum(t => t.Gists) }, // of two spellings, the one that more gists have
        StringComparer.Ordinal);

    /// <summary>
    /// The tags to show for a gist, in alphabetical order: all of them, or else first those of which a word occurs in the gist or title, and
    /// then the most used ones.
    /// </summary>
    public IReadOnlyList<string> For(Gist gist, string? title)
    {
        var words = WordsOf(string.Join(' ', gist.KeyPoints.Select(k => k.Text).Prepend(gist.Tldr).Prepend(title)));
        return [.. InOrder(_byKey.Values).OrderBy(t => WordsOf(t.Name).Overlaps(words) ? 0 : 1).Take(MaxShown).Select(t => t.Name).Order(StringComparer.Ordinal)];
    }

    /// <summary>The names as the library spells them, where it has them.</summary>
    public IReadOnlyList<string> Spell(IReadOnlyList<string> names) => [.. names.Select(n => _byKey.GetValueOrDefault(TagRules.KeyOf(n))?.Name ?? n)];

    private static IEnumerable<TagCount> InOrder(IEnumerable<TagCount> tags) => tags.OrderByDescending(t => t.Gists).ThenBy(t => t.Name, StringComparer.Ordinal);

    private static HashSet<string> WordsOf(string text)
    {
        var words = new string([.. text.Normalize(NormalizationForm.FormKC).ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. words.Where(w => !SmallWords.Contains(w))];
    }
}
