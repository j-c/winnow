using System.Text;

namespace Winnow.Core.Search;

/// <summary>A word that was typed, and what fits it exactly (matching.md, 2 and 3).</summary>
/// <param name="Joined">Its parts without the marks between them. "c#" stays as it is.</param>
/// <param name="IsWhole">It ends with a single letter, and another word follows. So that letter is no beginning: "b" would be in every gist.</param>
public sealed record TypedWord(IReadOnlyList<string> Parts, string Joined, bool IsWhole)
{
    private readonly bool _anywhere = Folding.HasNoSpaces(Joined);

    /// <summary>Whether a word of a gist, or a joined form, fits by itself: rules a and c.</summary>
    public bool Fits(string word) =>
        _anywhere ? word.Contains(Joined, StringComparison.Ordinal)
        : IsWhole && Parts.Count == 1 ? IsSame(Joined, word)
        : word.StartsWith(Joined, StringComparison.Ordinal);

    /// <summary>Whether a word of a gist fits one of several parts: rule b, for which the parts have to follow each other.</summary>
    public bool FitsPart(int part, string word) =>
        part < Parts.Count - 1 || IsWhole ? IsSame(Parts[part], word) : word.StartsWith(Parts[part], StringComparison.Ordinal);

    private static bool IsSame(string part, string word) => word == part || Folding.Bare(word) == part;
}

/// <summary>Reads what was typed.</summary>
public static class TypedWords
{
    /// <summary>Enough for a pasted paragraph.</summary>
    public const int MaxLength = 1000;

    /// <summary>Empty when there is no letter and no digit: then it is no search by words.</summary>
    public static IReadOnlyList<TypedWord> Read(string? text)
    {
        List<List<string>> words = [];
        var afterLetter = false;
        foreach (var chunk in Folding.Read(text ?? string.Empty))
        {
            var isLetter = chunk.Parts is [var only] && IsSingleLetter(only.Word);
            if (isLetter && afterLetter)
            {
                words[^1].Add(chunk.Parts[0].Word); // "b b c" is "b.b.c"
            }
            else
            {
                words.Add([.. chunk.Parts.Select(p => p.Word)]);
            }

            afterLetter = isLetter;
        }

        return [.. words
            .Select((parts, i) => new TypedWord(parts, parts.Count == 1 ? parts[0] : Folding.Join(parts), i < words.Count - 1 && IsSingleLetter(parts[^1])))
            .DistinctBy(word => string.Join(' ', word.Parts))]; // of a letter that comes twice, the first one is whole, and that is the stricter one
    }

    /// <summary>Not a digit, and not a sign that can be a word of its own.</summary>
    private static bool IsSingleLetter(string word) =>
        Rune.DecodeFromUtf16(word, out var letter, out var length) == System.Buffers.OperationStatus.Done
        && length == word.Length && Rune.IsLetter(letter) && !Folding.HasNoSpaces(word);
}
