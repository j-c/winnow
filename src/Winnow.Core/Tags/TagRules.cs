using System.Globalization;
using System.Text;

namespace Winnow.Core.Tags;

/// <summary>What a tag is, and when two spellings are the same tag (005 FR-001 to FR-006).</summary>
public static class TagRules
{
    public const int MaxTags = 5;
    public const int MaxLength = 30;
    public const int MaxWords = 3;

    /// <summary>Words that say what to do with a video or that it is one, and never a subject (005 FR-002).</summary>
    private static readonly string[] NoSubjects = ["watch", "skim", "skip", "video"];

    /// <summary>
    /// What two spellings of one tag have in common: compatibility form, lower case, without spaces, hyphens, dashes and invisible characters.
    /// Empty when nothing is left, or when the text is broken.
    /// </summary>
    public static string KeyOf(string name)
    {
        if (name.EnumerateRunes().Any(r => r == Rune.ReplacementChar))
        {
            return string.Empty;
        }

        var key = new StringBuilder();
        foreach (var rune in name.Normalize(NormalizationForm.FormKC).ToLowerInvariant().EnumerateRunes())
        {
            if (!Rune.IsWhiteSpace(rune) && Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.DashPunctuation or UnicodeCategory.Format or UnicodeCategory.Control))
            {
                key.Append(rune);
            }
        }

        return key.ToString();
    }

    /// <summary>
    /// What can be used of a model's answer: tidy, in lower case, each one once, at most <see cref="MaxTags"/>. One that is no good does not
    /// cost the others, and none is made up.
    /// </summary>
    public static IReadOnlyList<string> Accept(IReadOnlyList<string> answer)
    {
        HashSet<string> seen = [.. NoSubjects];
        return [.. answer.Select(name => Tidy(name ?? string.Empty)).Where(name => IsTag(name) && seen.Add(KeyOf(name))).Take(MaxTags)];
    }

    /// <summary>A name as it is stored: tidy, short enough, and with something left of it in its key.</summary>
    internal static bool IsTag(string name) =>
        name == Tidy(name) && name.Length <= MaxLength && name.Count(c => c == ' ') < MaxWords && KeyOf(name).Length is > 0 and <= MaxLength;

    private static string Tidy(string name) => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
}
