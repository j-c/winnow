using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Search;
using static Winnow.Core.Tests.Search.SearchTestData;

namespace Winnow.Core.Tests.Search;

/// <summary>The line that says why an item was found: what is chosen for it, where it is cut, and what is marked (matching.md, 6).</summary>
public class ExcerptTests
{
    private const string Long =
        "Thin air lets the dough rise much faster than at the sea, so the second rise takes only half of the time, and a cooler place helps it to keep its taste until it is baked in the evening.";

    private static KeyPointTexts Point(string text, string? quote = null) => new(text, quote);

    /// <summary>The line with its marked words in brackets.</summary>
    private static string? Why(ItemTexts item, string words, bool isDone = true)
    {
        if (Excerpt.Of(item, isDone, TypedWords.Read(words)) is not { } why)
        {
            return null;
        }

        var text = why.Text;
        foreach (var mark in why.Marks.Reverse())
        {
            text = text.Insert(mark.Start + mark.Length, "]").Insert(mark.Start, "[");
        }

        return $"{why.Place}: {text}";
    }

    private static string? InSummary(string tldr, string words) => Why(Texts("1", "Title", "Channel", Gist(tldr)), words)?["Summary: ".Length..];

    [Theory]
    [InlineData("rye", null)]
    [InlineData("rye kitchen", null)]
    [InlineData("", null)]
    [InlineData("...", null)]
    [InlineData("rye crust", "Summary: About the [crust].")]
    [InlineData("rye about", "Summary: [About] the crust.")]
    public void Only_a_row_that_does_not_show_all_words_needs_it(string words, string? line) =>
        Assert.Equal(line, Why(Texts("1", "Rye bread", "The Test Kitchen", Gist("About the crust.")), words));

    [Fact]
    public void An_item_that_is_not_finished_has_none() =>
        Assert.Null(Why(Texts("1", "Rye bread", gist: Gist("About the crust.")), "crust", isDone: false));

    [Fact]
    public void A_tag_is_taken_when_it_has_all_that_is_missing_and_else_the_text_with_most_of_it()
    {
        var gist = Gist(
            "Starts with water.",
            [Point("Oven and water."), Point("Water, oven and steam.", "steam in the oven, with water")],
            [new Addition(1, "Shows steam.", AdditionKind.Substance), new Addition(2, "An advert for umbrellas.", AdditionKind.Filler)],
            ["home baking", "steam oven", "water"]);
        var item = Texts("1", "Rye bread", "Channel", gist);

        Assert.Equal("Tag: [water]", Why(item, "water"));
        Assert.Equal("Tag: [steam] [oven]", Why(item, "rye oven steam"));
        Assert.Equal("KeyPoint: [Water], [oven] and [steam].", Why(item, "water steam oven")); // as good as its quote, and before it
        Assert.Equal("KeyPoint: [Oven] and [water].", Why(item, "oven water"));
        Assert.Equal("Quote: steam [in] the [oven], [with] water", Why(item, "in oven with"));
        Assert.Equal("Watching: [Shows] steam.", Why(item, "shows"));
        Assert.Equal("Summary: [Starts] with water.", Why(item, "starts baking")); // a text before a tag, when none has everything
        Assert.Null(Why(item, "umbrellas")); // was not found by it either
    }

    [Fact]
    public void Without_any_text_the_tag_with_most_of_it_is_taken() =>
        Assert.Equal("Tag: [steam] [oven]", Why(Texts("1", "Rye", gist: Gist(tags: ["glass", "steam oven"])), "glass steam oven"));

    [Theory]
    [InlineData("bbc", "News of the B.B.C. today", "News of the [B.B.C]. today")]
    [InlineData("wifi", "Better Wi-Fi at home", "Better [Wi-Fi] at home")]
    [InlineData("wi-fi", "Better wi fi at home", "Better [wi fi] at home")]
    [InlineData("wi", "Better Wi-Fi at home", "Better [Wi]-Fi at home")]
    [InlineData("sour", "Good sourdough, and more Sourdough.", "Good [sourdough], and more [Sourdough].")]
    [InlineData("creme", "A Crème brûlée", "A [Crème] brûlée")]
    [InlineData("glacer", "All glaciers move", "All [glaciers] move")]
    [InlineData("glacier", "A glaicer and a glacier", "A glaicer and a [glacier]")]
    [InlineData("c#", "Learn C# and C", "Learn [C#] and C")]
    [InlineData("rye", "🍞🍞 Rye", "🍞🍞 [Rye]")]
    [InlineData("ry rye", "Good rye", "Good [rye]")]
    [InlineData("料理", "今日の日本料理の本", "今日の日本[料理]の本")]
    [InlineData("アイス", "おいしいｱｲｽです", "おいしい[ｱｲｽ]です")]
    [InlineData("อาหาร", "ทำอาหารไทย", "ทำ[อาหาร]ไทย")]
    [InlineData("กิน", "เรากินข้าว", "เรา[กิน]ข้าว")]
    [InlineData("日本・料理", "本は 日本 料理", "本は [日本 料理]")]
    public void The_whole_word_is_marked_as_it_stands_in_the_gist(string words, string tldr, string marked) => Assert.Equal(marked, InSummary(tldr, words));

    [Theory]
    [InlineData("thin", "[Thin] air lets the dough rise much faster than at the sea, so the second rise takes only half of the time, and a cooler …")]
    [InlineData("second", "… at the sea, so the [second] rise takes only half of the time, and a cooler place helps it to keep its taste until it is …")]
    [InlineData("evening", "… it is baked in the [evening].")]
    [InlineData("thin evening", "[Thin] air lets the dough rise much faster than at the sea, so the second rise takes only half of the time, and a cooler …")]
    public void A_long_text_begins_at_a_word_shortly_before_the_found_one(string words, string line)
    {
        Assert.Equal(line, InSummary(Long, words));

        var piece = line.Replace("[", string.Empty).Replace("]", string.Empty).Trim('…', ' ');
        Assert.InRange(piece.Length, 1, 120);
        Assert.Contains(piece, Long);
    }

    [Fact]
    public void Text_of_up_to_120_characters_is_never_cut()
    {
        var whole = string.Join(' ', Enumerable.Repeat("water", 19)) + " baked"; // 119
        Assert.Equal(whole.Replace("baked", "[baked]."), InSummary(whole + ".", "baked"));
        Assert.StartsWith("… ", InSummary(whole + "..", "baked"));
    }

    [Fact]
    public void A_very_long_word_is_cut_and_no_character_in_halves()
    {
        Assert.Equal($"[{new string('x', 120)}]…", InSummary(new string('x', 300), "xxx"));
        Assert.Equal($"… and [{new string('x', 116)}]…", InSummary($"{new string('y', 50)} and {new string('x', 300)}", "xxx"));

        // Without spaces there is no word to begin at, so it begins with what was found.
        Assert.Equal($"…[料理]{new string('本', 118)}…", InSummary($"{new string('日', 40)}料理{new string('本', 200)}", "料理"));

        var bread = InSummary("a" + string.Concat(Enumerable.Repeat("🍞", 100)), "a");
        Assert.EndsWith("🍞…", bread);
    }

    /// <summary>The search and the line decide with the same rules, but each in its own way. So they are compared, with whatever can be typed.</summary>
    [Fact]
    public void Each_item_that_is_found_shows_all_words_in_its_row_or_has_a_line()
    {
        string[] pieces = ["a", "b", "ab", "É", "c#", "+", "料", "理", "ア", "-", ".", "’", " ", " ", " ", "glacier", "glaicer", "lake"];
        var lines = 0;
        for (var round = 0; round < 20_000; round++)
        {
            var random = new Random(round);
            string Make(int most) => string.Concat(Enumerable.Range(0, random.Next(1, most)).Select(_ => pieces[random.Next(pieces.Length)]));
            var item = Texts("1", Make(5), Make(4), Gist(Make(7), [Point(Make(7), Make(5))], tags: [Make(4)]));
            var words = TypedWords.Read(Make(5));
            var (all, row) = (IndexOf(item), IndexOf(item with { Gist = Gist() }));
            if (words.Count == 0 || all.Find(new Filter(words)) is { Exact.Count: 0, Similar.Count: 0 })
            {
                continue;
            }

            var showsAll = words.All(word => all.Find(new Filter([word])).Exact.Count > 0
                ? row.Find(new Filter([word])).Exact.Count > 0
                : row.Find(new Filter([word])).Similar.Count > 0);
            var why = Excerpt.Of(item, true, words);
            Assert.True(why is null == showsAll, $"Round {round}: '{string.Join("' '", words.Select(w => w.Joined))}' in {item.Title} | {item.ChannelName} | {item.Gist} has {why?.Text ?? "no line"}.");
            Assert.True(why is null || why.Marks.Count > 0, $"Round {round}: nothing is marked in {why?.Text}.");
            lines += why is null ? 0 : 1;
        }

        Assert.InRange(lines, 2000, 18_000); // or else it has compared too little
    }

    [Fact]
    public void Whatever_is_typed_the_marks_lie_in_the_text_in_their_order_and_apart()
    {
        foreach (var words in new[] { "rise", "the rise of", "s", "air dough", "taste baked evening", "tkaes haf" })
        {
            var why = Excerpt.Of(Texts("1", "Title", gist: Gist(Long)), true, TypedWords.Read(words))!;
            Assert.NotEmpty(why.Marks);
            Assert.All(why.Marks, m => Assert.True(m.Length > 0 && m.Start >= 0 && m.Start + m.Length <= why.Text.Length));
            Assert.All(why.Marks.Zip(why.Marks.Skip(1)), pair => Assert.True(pair.First.Start + pair.First.Length <= pair.Second.Start));
        }
    }
}
