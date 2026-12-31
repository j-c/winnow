using Winnow.Core.Abstractions;

namespace Winnow.Core.Search;

/// <summary>Where a found word stands in a text, counted in UTF-16 units.</summary>
public readonly record struct Mark(int Start, int Length);

/// <summary>
/// Why an item was found, for a row whose title and channel do not show it (matching.md, 6): a tag, or a piece of the gist, with the words that
/// fit in it.
/// </summary>
public sealed record Excerpt(TextPlace Place, string Text, IReadOnlyList<Mark> Marks)
{
    /// <summary>With more before the word, it would be cut off in a narrow column.</summary>
    private const int MostBefore = 20;

    private const int MostText = 120;

    /// <summary>Null when the row shows all of the words already, and without words.</summary>
    public static Excerpt? Of(ItemTexts item, bool isDone, IReadOnlyList<TypedWord> words)
    {
        var texts = SearchedText.Of(item, isDone).Select(t => new Candidate(t, Folding.Read(t.Text))).ToList();
        foreach (var word in words)
        {
            // Similar words only count when nothing fits exactly, as in the search itself.
            var hits = texts.ConvertAll(t => Exactly(word, t));
            if (hits.TrueForAll(h => h.Count == 0) && Similar.To(word.Joined) is { } similar)
            {
                hits = texts.ConvertAll(t => Alone(similar.Fits, t));
            }

            for (var i = 0; i < texts.Count; i++)
            {
                texts[i].Hits.Add(hits[i]);
            }
        }

        var missing = Enumerable.Range(0, words.Count)
            .Where(word => !texts.Exists(t => t.Text.Place is TextPlace.Title or TextPlace.Channel && t.Hits[word].Count > 0)).ToList();
        if (missing.Count == 0)
        {
            return null;
        }

        int Has(Candidate text) => missing.Count(word => text.Hits[word].Count > 0);
        Candidate? WithMost(IEnumerable<Candidate> some) => some.Where(t => Has(t) > 0).MaxBy(Has); // the first among equal ones
        var tags = texts.Where(t => t.Text.Place == TextPlace.Tag).ToList();
        var chosen = tags.Find(t => Has(t) == missing.Count) ?? WithMost(texts.Where(t => t.Text.Place > TextPlace.Tag)) ?? WithMost(tags);
        return chosen is null ? null : Cut(chosen, missing);
    }

    private sealed record Candidate(SearchedText Text, IReadOnlyList<Chunk> Chunks)
    {
        /// <summary>For each typed word, where it fits.</summary>
        public List<List<(int Start, int End)>> Hits { get; } = [];
    }

    private static List<(int Start, int End)> Exactly(TypedWord word, Candidate text)
    {
        var hits = Folding.HasNoSpaces(word.Joined) ? Inside(word, text) : Alone(word.Fits, text);
        if (word.Parts.Count > 1)
        {
            Part[] parts = [.. text.Chunks.SelectMany(c => c.Parts)];
            hits.AddRange(Enumerable.Range(0, Math.Max(0, parts.Length - word.Parts.Count + 1))
                .Where(at => Enumerable.Range(0, word.Parts.Count).All(part => word.FitsPart(part, parts[at + part].Word)))
                .Select(at => (parts[at].Start, parts[at + word.Parts.Count - 1].End)));
        }

        return hits;
    }

    /// <summary>In a writing without spaces a "word" of the gist can be a whole sentence, so only what was typed is marked in it.</summary>
    private static List<(int Start, int End)> Inside(TypedWord word, Candidate text) =>
    [
        .. text.Chunks.SelectMany(c => c.Parts).Where(p => word.Fits(p.Word))
            .Select(p => Folding.Within(text.Text.Text, p, p.Word.IndexOf(word.Joined, StringComparison.Ordinal), word.Joined.Length)),
        .. text.Chunks.Where(c => c.Joined is not null && word.Fits(c.Joined) && !c.Parts.Any(p => word.Fits(p.Word))).Select(Whole),
    ];

    /// <summary>Words that fit by themselves, and "B.B.C." as a whole where only all of it does.</summary>
    private static List<(int Start, int End)> Alone(Func<string, bool> fits, Candidate text)
    {
        List<(int Start, int End)> hits = [];
        foreach (var chunk in text.Chunks)
        {
            var parts = chunk.Parts.Where(p => fits(p.Word)).Select(p => (p.Start, p.End)).ToList();
            hits.AddRange(parts.Count == 0 && chunk.Joined is not null && fits(chunk.Joined) ? [Whole(chunk)] : parts);
        }

        return hits;
    }

    private static (int Start, int End) Whole(Chunk chunk) => (chunk.Parts[0].Start, chunk.Parts[^1].End);

    private static Excerpt Cut(Candidate chosen, List<int> missing)
    {
        var text = chosen.Text.Text;
        var (start, end) = (0, text.Length);
        if (chosen.Text.Place != TextPlace.Tag && text.Length > MostText)
        {
            var first = missing.SelectMany(word => chosen.Hits[word]).Min();
            start = Enumerable.Range(Math.Max(0, first.Start - MostBefore), Math.Min(first.Start, MostBefore) + 1)
                .First(at => at == first.Start || at == 0 || (char.IsWhiteSpace(text[at - 1]) && !char.IsWhiteSpace(text[at])));
            end = EndOf(text, start, first.End);
        }

        var before = start == 0 ? string.Empty : char.IsWhiteSpace(text[start - 1]) ? "… " : "…";
        var after = end == text.Length ? string.Empty : char.IsWhiteSpace(text[end]) ? " …" : "…";
        return new Excerpt(chosen.Text.Place, before + text[start..end] + after, MarksIn(chosen.Hits.SelectMany(h => h), start, end, before.Length));
    }

    /// <summary>The end of a word, unless that would cut off the one that was found.</summary>
    private static int EndOf(string text, int start, int foundEnd)
    {
        if (text.Length - start <= MostText)
        {
            return text.Length;
        }

        var most = start + MostText;
        for (var at = most; at >= foundEnd; at--)
        {
            if (char.IsWhiteSpace(text[at]) && !char.IsWhiteSpace(text[at - 1]))
            {
                return at;
            }
        }

        return char.IsLowSurrogate(text[most]) ? most - 1 : most;
    }

    /// <summary>In their order, and as one where two words fit the same place.</summary>
    private static List<Mark> MarksIn(IEnumerable<(int Start, int End)> hits, int start, int end, int shift)
    {
        List<Mark> marks = [];
        foreach (var (from, to) in hits.Where(h => h.Start < end && h.End > start).Select(h => (Math.Max(h.Start, start), Math.Min(h.End, end))).Order())
        {
            var at = from - start + shift;
            if (marks.Count > 0 && marks[^1] is var last && at < last.Start + last.Length)
            {
                marks[^1] = last with { Length = Math.Max(last.Length, to - from + at - last.Start) };
            }
            else
            {
                marks.Add(new Mark(at, to - from));
            }
        }

        return marks;
    }
}
