using System.Text.Json;
using Winnow.Core.Gists;
using Winnow.Core.Search;
using Winnow.TestSupport;
using static Winnow.Core.Tests.Search.SearchTestData;

namespace Winnow.Core.Tests.Search;

/// <summary>When a word is similar to another one, and that an item is never exact and similar at once (matching.md, 4 and 5).</summary>
public class SimilarTests
{
    private sealed record Mistake(string Typed, string Right);

    private static readonly Mistake[] Mistakes = JsonSerializer.Deserialize<Mistake[]>(
        File.ReadAllText(Path.Combine(RepoPaths.Fixtures, "mistyped.json")), JsonSerializerOptions.Web)!;

    public static TheoryData<string, string> All => [.. Mistakes.Select(m => (m.Typed, m.Right))];

    private static (string Exact, string Similar) Find(LibraryIndex index, string typed)
    {
        var found = index.Find(new Filter(TypedWords.Read(typed)));
        return (string.Join(' ', found.Exact), string.Join(' ', found.Similar));
    }

    [Fact]
    public void There_are_at_least_fifty() => Assert.True(Mistakes.DistinctBy(m => m.Typed).Count() >= 50, $"Only {Mistakes.Length}.");

    [Theory]
    [MemberData(nameof(All))]
    public void SC004_A_mistyped_word_finds_the_gist_as_a_similar_one(string typed, string right) =>
        Assert.Equal((string.Empty, "2"), Find(Titles("Something else", $"All about {right} today", "Elsewhere"), typed));

    [Theory]
    // Up to three letters: none
    [InlineData("rye", "rys", false)]
    [InlineData("bbc", "bbd", false)]
    // Four: one step, whole words
    [InlineData("tide", "tude", true)]
    [InlineData("tide", "tid", true)]
    [InlineData("tide", "tides", true)]
    [InlineData("tide", "dite", false)]
    [InlineData("tide", "tudes", false)]
    [InlineData("tide", "tudeful", false)]
    // Five to seven: one step, also beginnings
    [InlineData("bread", "braed", true)]
    [InlineData("bread", "breakfast", true)]
    [InlineData("bread", "brakfast", false)]
    [InlineData("bread", "brad", true)]
    [InlineData("bread", "bra", false)]
    [InlineData("pottery", "potrey", false)]
    // Eight and more: two steps, also beginnings
    [InlineData("knitting", "kntting", true)]
    [InlineData("knitting", "kniting", true)]
    [InlineData("knitting", "knottnig", true)]
    [InlineData("knitting", "kottnig", false)]
    [InlineData("altitude", "alttiudes", true)]
    [InlineData("altitude", "alps", false)]
    // The limits between them, in letters and not in anything else
    [InlineData("sevenly", "sevemky", false)]
    [InlineData("eighteen", "eigtheem", true)]
    [InlineData("crème", "creem", true)]
    public void As_many_steps_are_allowed_as_the_word_is_long(string typed, string word, bool isSimilar)
    {
        var prepared = TypedWords.Read(typed)[0].Joined;

        Assert.Equal(isSimilar, Similar.To(prepared)?.Fits(word) ?? false);
    }

    [Theory]
    [InlineData("c++x")]
    [InlineData("java#")]
    [InlineData("mp3s")]
    [InlineData("windows11")]
    [InlineData("日本料理教室")]
    [InlineData("ทำอาหารไทย")]
    [InlineData("rye")]
    public void Signs_digits_writings_without_spaces_and_short_words_have_no_similar_ones(string typed) => Assert.Null(Similar.To(typed));

    [Fact]
    public void The_steps_are_the_least_ones_whichever_way_they_are_counted()
    {
        var random = new Random(1);
        string Word(int length) => new([.. Enumerable.Range(0, length).Select(_ => (char)('a' + random.Next(2)))]); // two letters, so that many are similar
        var similar = 0;
        for (var n = 0; n < 20_000; n++)
        {
            var (typed, word) = (Word(random.Next(4, 11)), Word(random.Next(1, 13)));
            var allowed = typed.Length < 8 ? 1 : 2;
            var expected = typed.Length == 4
                ? Steps(typed, word) <= allowed
                : Enumerable.Range(0, word.Length + 1).Any(length => Steps(typed, word[..length]) <= allowed);
            Assert.True(expected == Similar.To(typed)!.Fits(word), $"{typed} and {word}");
            similar += expected ? 1 : 0;
        }

        Assert.InRange(similar, 500, 19_500); // or it would prove nothing
    }

    /// <summary>The same in the slowest and simplest way.</summary>
    private static int Steps(string one, string other)
    {
        var steps = new int[one.Length + 1, other.Length + 1];
        for (var i = 0; i <= one.Length; i++)
        {
            for (var j = 0; j <= other.Length; j++)
            {
                steps[i, j] = i == 0 ? j : j == 0 ? i : Math.Min(Math.Min(steps[i - 1, j], steps[i, j - 1]) + 1, steps[i - 1, j - 1] + (one[i - 1] == other[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && one[i - 1] == other[j - 2] && one[i - 2] == other[j - 1])
                {
                    steps[i, j] = Math.Min(steps[i, j], steps[i - 2, j - 2] + 1);
                }
            }
        }

        return steps[one.Length, other.Length];
    }

    [Fact]
    public void Every_word_has_to_fit_and_one_that_is_only_similar_makes_the_item_similar()
    {
        var index = Titles("Rye bread", "Rye braed", "Rey bread", "Oat bread", "Bread and braed of rye");

        Assert.Equal(("5 1", "2"), Find(index, "rye bread"));
        Assert.Equal(("5 4 3 1", "2"), Find(index, "bread"));
        Assert.Equal((string.Empty, string.Empty), Find(index, "rye baguette"));
        Assert.Equal((string.Empty, "5 2 1"), Find(index, "rye braad"));
    }

    [Fact]
    public void No_item_is_in_both_lists_and_none_in_two_places_of_one()
    {
        var index = IndexOf([.. InventedLibrary.Make(InventedLibrary.SeveralPages).Select((g, n) => Texts($"{n:D4}", g.Title, g.Channel, g.Done ? Gist(g.Tldr) : null))]);
        foreach (var typed in new[] { "bread", "sourdugh", "water careful", "mashine signal", "naive", "" })
        {
            var found = index.Find(new Filter(TypedWords.Read(typed)));
            Assert.Empty(found.Exact.Intersect(found.Similar));
            Assert.Equal(found.Exact.OrderDescending(StringComparer.Ordinal), found.Exact);
            Assert.Equal(found.Similar.Distinct().OrderDescending(StringComparer.Ordinal), found.Similar);
        }

        Assert.Empty(index.Find(new Filter([])).Similar); // without words everything that fits is exact
    }

    [Fact]
    public void Verdicts_and_tags_have_to_fit_exactly_and_tags_can_count_the_similar_ones_too()
    {
        var index = IndexOf(
            Texts("1", "Rye bread", gist: Gist(tags: ["baking"])), Texts("2", "Rye braed", gist: Gist(tags: ["baking", "typing"])), Texts("3", "Rye braed", gist: Gist()));
        var bread = new Filter(TypedWords.Read("bread"));

        Assert.Equal(["2"], index.Find(bread with { TagKeys = ["baking"] }).Similar);
        Assert.Equal(["3"], index.Find(bread with { Untagged = true }).Similar);
        Assert.Equal(["2"], index.Find(bread with { Verdicts = [Verdict.Skip] }, new Dictionary<string, Verdict> { ["1"] = Verdict.Skip, ["2"] = Verdict.Skip }).Similar);

        Assert.Equal(["baking 1"], index.Offer(bread, []).Tags.Select(t => $"{t.Name} {t.Count}"));
        var all = index.Offer(bread, [], withSimilar: true);
        Assert.Equal(["baking 2", "typing 1"], all.Tags.Select(t => $"{t.Name} {t.Count}"));
        Assert.Equal(1, all.Untagged);
    }
}
