using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Tags;

namespace Winnow.Core.Search;

/// <summary>What is searched for. Without anything it is the whole library.</summary>
/// <param name="Item">Only this item: tells whether it fits.</param>
public sealed record Filter(IReadOnlyList<TypedWord> Words, string? Item = null)
{
    /// <summary>One of them is enough. None: whatever the verdict.</summary>
    public IReadOnlyList<Verdict> Verdicts { get; init; } = [];

    /// <summary>All of them are needed, by their keys (<see cref="TagRules.KeyOf"/>).</summary>
    public IReadOnlyList<string> TagKeys { get; init; } = [];

    /// <summary>Only gists that have no tag. An item without a gist is none of them.</summary>
    public bool Untagged { get; init; }
}

/// <summary>The IDs of what a search finds, newest first. None is in both.</summary>
/// <param name="Similar">Every word fits, but at least one of them only by a similar spelling.</param>
public sealed record Found(IReadOnlyList<string> Exact, IReadOnlyList<string> Similar);

/// <summary>A tag, and how many of the gists that a search finds have it.</summary>
public sealed record OfferedTag(string Name, int Count);

/// <summary>What the gists that a search finds can be narrowed by.</summary>
/// <param name="Tags">The most frequent first, then by the alphabet.</param>
/// <param name="Untagged">How many of these gists have no tag.</param>
public sealed record OfferedTags(IReadOnlyList<OfferedTag> Tags, int Untagged);

/// <summary>
/// The words of the whole library at one moment (specs/009-library-search/data-model.md). Each different word is there once and has a
/// number, and an item has only numbers. A change gives a new index, so that a search which is running goes on with one state.
/// </summary>
public sealed class LibraryIndex
{
    public static readonly LibraryIndex Empty = new(new WordNumbers(), []);

    private readonly WordNumbers _numbers;
    private readonly string[] _words;
    private readonly Entry[] _newestFirst;

    private LibraryIndex(WordNumbers numbers, Entry[] newestFirst)
    {
        _numbers = numbers;
        _words = numbers.ToArray();
        _newestFirst = newestFirst;
    }

    public int Count => _newestFirst.Length;

    /// <summary>Those of these items whose texts have to be read, because they are new or have changed.</summary>
    public IReadOnlyList<ItemState> OutOfDate(IReadOnlyList<ItemState> states)
    {
        var known = _newestFirst.Select(e => e.State).ToHashSet();
        return [.. states.Where(s => !known.Contains(s))];
    }

    /// <summary>The library with exactly these items. The texts are those of <see cref="OutOfDate"/>; an item without them is gone by now.</summary>
    /// <remarks>One call at a time: the indexes that come from each other share their numbers.</remarks>
    public LibraryIndex With(IReadOnlyList<ItemState> states, IReadOnlyDictionary<string, ItemTexts> texts)
    {
        var numbers = ReferenceEquals(this, Empty) ? new WordNumbers() : _numbers;
        var known = _newestFirst.ToDictionary(e => e.State);
        return new LibraryIndex(numbers, [.. states
            .Select(state => known.GetValueOrDefault(state) ?? (texts.TryGetValue(state.Id, out var read) ? Entry.Of(state, read, numbers) : null))
            .OfType<Entry>()
            .OrderByDescending(e => e.State.Id, StringComparer.Ordinal)]);
    }

    /// <param name="verdicts">Those of the library at this moment. Only needed for a filter that has some.</param>
    public Found Find(Filter filter, IReadOnlyDictionary<string, Verdict>? verdicts = null)
    {
        var fitting = Narrow(filter, verdicts);
        return new Found(
            [.. fitting.Where(f => f.IsExact).Select(f => f.Entry.State.Id)],
            [.. fitting.Where(f => !f.IsExact).Select(f => f.Entry.State.Id)]);
    }

    /// <summary>The tags of the gists that <see cref="Find"/> finds.</summary>
    /// <param name="like">Only tags that every one of these words fits.</param>
    /// <param name="withSimilar">Counts the similar ones as well.</param>
    public OfferedTags Offer(Filter filter, IReadOnlyList<TypedWord> like, bool withSimilar = false, IReadOnlyDictionary<string, Verdict>? verdicts = null)
    {
        var found = Narrow(filter, verdicts).Where(f => f.IsExact || withSimilar).Select(f => f.Entry).ToList();
        var fits = like.Select(Fits).ToList();
        var tags = found.SelectMany(e => e.Tags)
            .GroupBy(t => t.Key, StringComparer.Ordinal)
            .Where(same => same.Any(t => fits.TrueForAll(fit => fit(t.Text))))
            .Select(same => new OfferedTag(NameOf(same), same.Count()));
        return new OfferedTags(
            [.. tags.OrderByDescending(t => t.Count).ThenBy(t => InTheAlphabet(t.Name), StringComparer.Ordinal).ThenBy(t => t.Name, StringComparer.Ordinal)],
            found.Count(e => e.IsUntagged));
    }

    /// <summary>Of two spellings, the one that more gists have, as in <see cref="LibraryTags"/>.</summary>
    private static string NameOf(IEnumerable<Tag> same) =>
        same.GroupBy(t => t.Name, StringComparer.Ordinal).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;

    /// <summary>With "Ä" beside "A" and not behind "Z", whatever languages the system knows.</summary>
    private static string InTheAlphabet(string name) => string.Join(' ', Folding.Read(name).SelectMany(c => c.Parts).Select(p => p.Word));

    private readonly record struct Fitting(Entry Entry, bool IsExact);

    private IReadOnlyList<Fitting> Narrow(Filter filter, IReadOnlyDictionary<string, Verdict>? verdicts)
    {
        List<Fitting> left =
        [
            .. _newestFirst.Where(e =>
                (filter.Item is null || e.State.Id == filter.Item)
                && HasOneOf(filter.Verdicts, e.State, verdicts)
                && (!filter.Untagged || e.IsUntagged)
                && filter.TagKeys.All(key => e.Tags.Any(t => t.Key == key)))
                .Select(e => new Fitting(e, IsExact: true)),
        ];
        foreach (var word in filter.Words)
        {
            if (left.Count == 0)
            {
                break;
            }

            var fits = Fits(word);
            var isSimilar = FitsSimilarly(word);
            left = [.. left.Select(f => f with { IsExact = f.IsExact && fits(f.Entry.Text) }).Where(f => f.IsExact || fits(f.Entry.Text) || isSimilar(f.Entry.Text))];
        }

        return left;
    }

    /// <summary>As the row shows it, which has a verdict only when the item is finished.</summary>
    private static bool HasOneOf(IReadOnlyList<Verdict> wanted, ItemState item, IReadOnlyDictionary<string, Verdict>? verdicts) =>
        wanted.Count == 0 || (item.Status == ItemStatus.Done && verdicts is not null && verdicts.TryGetValue(item.Id, out var verdict) && wanted.Contains(verdict));

    /// <summary>Looks at each different word once, and then only at numbers.</summary>
    private Func<Numbers, bool> Fits(TypedWord typed)
    {
        var alone = Array.ConvertAll(_words, typed.Fits);
        if (typed.Parts.Count == 1)
        {
            return text => text.HasOne(alone);
        }

        bool[][] parts = [.. typed.Parts.Select((_, part) => Array.ConvertAll(_words, word => typed.FitsPart(part, word)))];
        return text => text.HasOne(alone) || text.HasInARow(parts);
    }

    /// <summary>Looks at a word only when an item that is left has it, and at each only once: comparing two spellings takes longer.</summary>
    private Func<Numbers, bool> FitsSimilarly(TypedWord typed)
    {
        if (Similar.To(typed.Joined) is not { } similar)
        {
            return _ => false;
        }

        var known = new bool?[_words.Length];
        return text => text.HasOne(number => known[number] ??= similar.Fits(_words[number]));
    }

    /// <param name="Tags">Those of its gist, once that is finished.</param>
    private sealed record Entry(ItemState State, Numbers Text, IReadOnlyList<Tag> Tags)
    {
        public bool IsUntagged => State.Status == ItemStatus.Done && Tags.Count == 0;

        public static Entry Of(ItemState state, ItemTexts item, WordNumbers numbers)
        {
            var isDone = state.Status == ItemStatus.Done;
            return new Entry(
                state,
                Numbers.Of(SearchedText.Of(item, isDone).Select(t => t.Text), numbers),
                isDone && item.Gist is { } gist ? [.. gist.Tags.Select(t => new Tag(t.Name, t.Key, Numbers.Of([t.Name], numbers)))] : []);
        }
    }

    private sealed record Tag(string Name, string Key, Numbers Text);

    /// <summary>Texts as the numbers of their words.</summary>
    /// <param name="InOrder">With <see cref="WordNumbers.Gap"/> between two texts, so that nothing fits across them.</param>
    /// <param name="Joined">"bbc", where a text has "B.B.C.".</param>
    private sealed record Numbers(int[] InOrder, int[] Joined)
    {
        public static Numbers Of(IEnumerable<string> texts, WordNumbers numbers)
        {
            List<int> inOrder = [];
            HashSet<int> joined = [];
            foreach (var text in texts)
            {
                foreach (var chunk in Folding.Read(text))
                {
                    inOrder.AddRange(chunk.Parts.Select(p => numbers.Of(p.Word)));
                    if (chunk.Joined is not null)
                    {
                        joined.Add(numbers.Of(chunk.Joined));
                    }
                }

                inOrder.Add(WordNumbers.Gap);
            }

            return new Numbers([.. inOrder], [.. joined]);
        }

        public bool HasOne(bool[] fits) => HasOne(n => fits[n]);

        public bool HasOne(Predicate<int> fits) => Array.Exists(InOrder, fits) || Array.Exists(Joined, fits);

        public bool HasInARow(bool[][] parts)
        {
            for (var start = 0; start <= InOrder.Length - parts.Length; start++)
            {
                var part = 0;
                while (part < parts.Length && parts[part][InOrder[start + part]])
                {
                    part++;
                }

                if (part == parts.Length)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gives each different word a number. Only grows, so that a number means the same in every index that comes from another.</summary>
    private sealed class WordNumbers
    {
        /// <summary>The number of no word. Nothing that was typed fits it.</summary>
        public const int Gap = 0;

        private readonly Dictionary<string, int> _numbers = new(StringComparer.Ordinal) { [string.Empty] = Gap };

        public int Of(string word)
        {
            if (!_numbers.TryGetValue(word, out var number))
            {
                number = _numbers.Count;
                _numbers.Add(word, number);
            }

            return number;
        }

        public string[] ToArray()
        {
            var words = new string[_numbers.Count];
            foreach (var (word, number) in _numbers)
            {
                words[number] = word;
            }

            return words;
        }
    }
}
