using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;
using static Winnow.Core.Tests.Search.SearchTestData;

namespace Winnow.Core.Tests.Search;

/// <summary>When a word and an item fit exactly (matching.md, 3 and 5), and how the index changes (data-model.md).</summary>
public class LibraryIndexTests
{
    [Theory]
    [InlineData("sour", "Sourdough at high altitude", true)]
    [InlineData("dough", "Sourdough at high altitude", false)]
    [InlineData("bbc", "News of the B.B.C. today", true)]
    [InlineData("bb", "News of the B.B.C. today", true)]
    [InlineData("bc", "News of the B.B.C. today", false)]
    [InlineData("wi-fi", "Better wi fi", true)]
    [InlineData("wi-f", "Better wi fi", true)]
    [InlineData("wi-fi", "Better wi or fi", false)]
    [InlineData("w-fi", "Better wi fi", false)]
    [InlineData("wi fi", "Fire in the Wild", true)]
    [InlineData("b.b.c.", "The B B C", true)]
    [InlineData("b.b.c.", "The B C", false)]
    [InlineData("料理", "日本料理の本", true)]
    [InlineData("料理", "日本・料・理", true)]
    [InlineData("料 本", "日本料理", true)]
    [InlineData("อาหาร", "ทำอาหารไทย", true)]
    public void A_word_fits_by_its_beginning_by_its_parts_in_a_row_or_anywhere_in_a_writing_without_spaces(string typed, string title, bool fits) =>
        Assert.Equal(fits ? "1" : string.Empty, Titles(title).Find(typed));

    [Theory]
    [InlineData("b bread", "Bread and butter", false)]
    [InlineData("b bread", "Plan B: bread", true)]
    [InlineData("bread b", "Bread and butter", true)]
    [InlineData("c language", "The C# language", true)]
    [InlineData("c language", "The cat language", false)]
    [InlineData("c# language", "The C language", false)]
    [InlineData("b b c", "Bring bread and cheese", false)]
    [InlineData("b b c news", "The B B cat news", false)]
    [InlineData("b b c news", "The B B C news", true)]
    [InlineData("5 tips", "50 tips", true)]
    public void A_single_letter_with_a_word_after_it_is_a_whole_word(string typed, string title, bool fits) =>
        Assert.Equal(fits ? "1" : string.Empty, Titles(title).Find(typed));

    [Fact]
    public void Every_word_has_to_fit_but_anywhere_and_in_any_order()
    {
        var index = IndexOf(
            Texts("1", "Rye bread", "A bakery", Gist("How long it rests.")),
            Texts("2", "Rye fields", "A farm", Gist("How long it grows.")));

        Assert.Equal("1", index.Find("rests bakery rye"));
        Assert.Equal("2 1", index.Find("long rye"));
        Assert.Equal(string.Empty, index.Find("rye bakery grows"));
    }

    [Fact]
    public void Parts_in_a_row_never_reach_from_one_text_into_the_next()
    {
        var index = IndexOf(
            Texts("1", "All about wi", "fi and more", Gist("The wi", [new("fi first", "and wi"), new("fi", null)], [new Addition(1, "wi", AdditionKind.Substance)], ["fi", "wi"])));

        Assert.Equal(string.Empty, index.Find("wi-fi"));
    }

    [Theory]
    [InlineData("intitle", true)]
    [InlineData("inchannel", true)]
    [InlineData("intag", true)]
    [InlineData("insummary", true)]
    [InlineData("inpoint", true)]
    [InlineData("inquote", true)]
    [InlineData("inwatching", true)]
    [InlineData("infiller", false)]
    public void These_texts_are_searched(string typed, bool found)
    {
        var index = IndexOf(Texts("1", "intitle", "inchannel", Gist(
            "insummary", [new("inpoint", "inquote")], [new Addition(1, "inwatching", AdditionKind.Substance), new Addition(2, "infiller", AdditionKind.Filler)], ["intag"])));

        Assert.Equal(found ? "1" : string.Empty, index.Find(typed));
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.FetchingCaptions)]
    [InlineData(ItemStatus.Summarising)]
    [InlineData(ItemStatus.Failed)]
    public void An_item_that_is_not_done_has_only_its_title_and_its_channel(ItemStatus status)
    {
        var texts = Texts("1", "Rye", "A bakery", Gist("half written", tags: ["bread"]));
        var index = LibraryIndex.Empty.With([State("1", status)], new Dictionary<string, ItemTexts> { ["1"] = texts });

        Assert.Equal("1", index.Find("rye bakery"));
        Assert.Equal(string.Empty, index.Find("written"));
        Assert.Equal(string.Empty, index.Find("bread"));
    }

    [Fact]
    public void An_item_without_title_and_channel_yet_is_only_there_without_words()
    {
        var index = LibraryIndex.Empty.With([State("1", ItemStatus.Queued)], new Dictionary<string, ItemTexts> { ["1"] = Texts("1") });

        Assert.Equal("1", index.Find(". "));
        Assert.Equal(string.Empty, index.Find("a"));
    }

    [Fact]
    public void The_newest_come_first_whatever_order_they_are_read_in() => Assert.Equal("3 2 1", IndexOf(
        Texts("2", "Bread", gist: Gist()), Texts("3", "Bread", gist: Gist()), Texts("1", "Bread", gist: Gist())).Find("bread"));

    [Fact]
    public void Only_what_differs_has_to_be_read_again()
    {
        var index = IndexOf(Texts("1", "One"), Texts("2", "Two"), Texts("3", "Three"), Texts("4", "Four"));

        Assert.Empty(index.OutOfDate([State("1"), State("2"), State("3")]));
        Assert.Equal(
            ["1", "2", "3", "5"],
            index.OutOfDate([State("1", minute: 1), State("2", ItemStatus.Failed), State("3", additions: false), State("4"), State("5")]).Select(s => s.Id));
    }

    [Fact]
    public void An_entry_is_replaced_added_and_removed_and_the_index_before_stays_as_it_was()
    {
        var before = Titles("Rye bread", "Sourdough", "Glaciers");
        var after = before.With(
            [State("1", minute: 1), State("2"), State("4")],
            new Dictionary<string, ItemTexts> { ["1"] = Texts("1", "Tides"), ["4"] = Texts("4", "Sourdough again") });

        Assert.Equal("4 2", after.Find("sourdough"));
        Assert.Equal("1", after.Find("tides"));
        Assert.Equal(string.Empty, after.Find("rye"));
        Assert.Equal(string.Empty, after.Find("glaciers"));
        Assert.Equal(3, after.Count);

        Assert.Equal("1", before.Find("rye"));
        Assert.Equal("3", before.Find("glaciers"));
        Assert.Equal(string.Empty, before.Find("tides"));
        Assert.Equal(3, before.Count);
    }

    [Fact]
    public void An_item_that_was_deleted_before_its_texts_were_read_is_not_there_and_is_asked_for_again()
    {
        var index = LibraryIndex.Empty.With([State("1"), State("2")], new Dictionary<string, ItemTexts> { ["2"] = Texts("2", "Bread") });

        Assert.Equal("2", index.Find(string.Empty));
        Assert.Equal(["1"], index.OutOfDate([State("1"), State("2")]).Select(s => s.Id));
    }

    [Fact]
    public void One_item_can_be_asked_for()
    {
        var index = Titles("Bread", "Bread too", "Glaciers");

        Assert.Equal(["2"], index.Find(new Filter(TypedWords.Read("bread"), Item: "2")).Exact);
        Assert.Empty(index.Find(new Filter(TypedWords.Read("bread"), Item: "3")).Exact);
        Assert.Empty(index.Find(new Filter(TypedWords.Read("bread"), Item: "9")).Exact);
        Assert.Equal(["3"], index.Find(new Filter([], Item: "3")).Exact);
    }
}
