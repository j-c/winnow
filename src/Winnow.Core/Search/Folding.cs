using System.Globalization;
using System.Text;

namespace Winnow.Core.Search;

/// <summary>A prepared word, and where it stands in the text that it is from.</summary>
public readonly record struct Part(string Word, int Start, int End);

/// <summary>What stands between two spaces: its parts, cut at the marks, and all of them together without the marks.</summary>
public sealed record Chunk(IReadOnlyList<Part> Parts)
{
    /// <summary>"bbc" for "B.B.C.". Null for a chunk of one part.</summary>
    public string? Joined { get; } = Parts.Count == 1 ? null : Folding.Join(Parts.Select(p => p.Word));
}

/// <summary>
/// What counts as the same word (specs/009-library-search/contracts/matching.md, 1): without accents, marks and case, whatever the language.
/// What is typed and what is in a gist both go through here, and nothing else decides it.
/// </summary>
public static class Folding
{
    private const string Cut = " ";

    /// <summary>What ASCII characters become, because nearly every text is made of them.</summary>
    private static readonly string[] Ascii = [.. Enumerable.Range(0, 128).Select(n => Prepare(new Rune(n)))];

    public static IReadOnlyList<Chunk> Read(string text)
    {
        List<Chunk> chunks = [];
        List<Part> parts = [];
        var word = new StringBuilder();
        var (start, end, at) = (0, 0, 0);

        void EndPart()
        {
            if (word.Length > 0)
            {
                parts.Add(new Part(word.ToString(), start, end));
                word.Clear();
            }
        }

        void EndChunk()
        {
            EndPart();
            if (parts.Count > 0)
            {
                chunks.Add(new Chunk([.. parts]));
                parts.Clear();
            }
        }

        foreach (var rune in text.EnumerateRunes())
        {
            var next = at + rune.Utf16SequenceLength;
            if (Rune.IsWhiteSpace(rune))
            {
                EndChunk();
            }
            else
            {
                var prepared = rune.IsAscii ? Ascii[rune.Value] : Prepare(rune);
                foreach (var letter in prepared)
                {
                    var sign = letter is '+' or '#';
                    if (letter == Cut[0] || (sign ? word.Length == 0 || char.IsDigit(word[^1]) : word.Length > 0 && word[^1] is '+' or '#'))
                    {
                        EndPart(); // "+" and "#" belong to a word only behind a letter, and end it: "C++", but not "1+1"
                    }

                    if (letter != Cut[0] && !(sign && word.Length == 0))
                    {
                        start = word.Length == 0 ? at : start;
                        word.Append(letter);
                    }
                }

                end = word.Length > 0 ? next : end; // an accent of its own belongs to the letter before it
            }

            at = next;
        }

        EndChunk();
        return chunks;
    }

    /// <summary>Whether it has letters of a writing that puts no spaces between words, so that a word can begin anywhere.</summary>
    public static bool HasNoSpaces(string word) => word.EnumerateRunes().Any(r => r.Value is
        (>= 0x0E00 and <= 0x0EFF) // Thai, Lao
        or (>= 0x1000 and <= 0x109F) or (>= 0x1780 and <= 0x17FF) // Burmese, Khmer
        or (>= 0x3005 and <= 0x3007) or (>= 0x3040 and <= 0x30FF) or (>= 0x31F0 and <= 0x31FF) // Japanese
        or (>= 0x3400 and <= 0x4DBF) or (>= 0x4E00 and <= 0x9FFF) or (>= 0x20000 and <= 0x3FFFF)); // Chinese characters

    /// <summary>Where some of the letters of a part stand in the text that it is from. One letter there can be several here, or none.</summary>
    internal static (int Start, int End) Within(string text, Part part, int first, int count)
    {
        var (start, at, letters) = (part.Start, part.Start, 0);
        foreach (var rune in text[part.Start..part.End].EnumerateRunes())
        {
            var more = Prepare(rune).Length;
            if (more > 0 && letters >= first + count)
            {
                break; // not before, so that an accent of its own stays with its letter
            }

            start = letters <= first && letters + more > first ? at : start;
            letters += more;
            at += rune.Utf16SequenceLength;
        }

        return (start, at);
    }

    /// <summary>The parts of a chunk as one word, without any mark.</summary>
    internal static string Join(IEnumerable<string> parts) => string.Concat(parts.Select(Bare));

    /// <summary>"c" for "c#".</summary>
    internal static string Bare(string part) => part.TrimEnd('+', '#');

    /// <summary>Its plain letters and digits, <see cref="Cut"/> for a mark, and nothing for what cannot be seen.</summary>
    private static string Prepare(Rune rune)
    {
        if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.OtherNotAssigned)
        {
            return Cut; // .NET refuses to normalise some of these
        }

        var prepared = new StringBuilder();
        foreach (var part in rune.ToString().Normalize(NormalizationForm.FormKD).EnumerateRunes())
        {
            var lower = Rune.ToLowerInvariant(part);
            prepared.Append(Rune.GetUnicodeCategory(part) switch
            {
                UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark => string.Empty,
                UnicodeCategory.Format or UnicodeCategory.Control => string.Empty,
                _ when lower.Value is >= 0x02B0 and <= 0x02FF => Cut, // apostrophes that Unicode counts as letters: "Hawaiʻi"
                _ => Plain(lower.Value) ?? (Rune.IsLetterOrDigit(lower) || lower.Value is '+' or '#' ? lower.ToString() : Cut),
            });
        }

        return prepared.ToString();
    }

    /// <summary>Letters that Unicode does not take apart.</summary>
    private static string? Plain(int lower) => lower switch
    {
        'ß' => "ss",
        'æ' => "ae",
        'œ' => "oe",
        'ø' => "o",
        'đ' or 'ð' => "d",
        'þ' => "th",
        'ł' => "l",
        'ı' => "i",
        'ħ' => "h",
        'ŧ' => "t",
        'ς' => "σ",
        _ => null,
    };
}
