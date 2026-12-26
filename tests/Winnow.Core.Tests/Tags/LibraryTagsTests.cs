using Winnow.Core.Gists;
using Winnow.Core.Tags;

namespace Winnow.Core.Tests.Tags;

/// <summary>Which tags of the library the model is shown, and whose spelling counts (005 research R3, data-model.md).</summary>
public class LibraryTagsTests
{
    private const string Title = "Rye at Home";

    private static Gist Gist() => Core.Gists.Gist.Create(
        "item-1", "en", "How the dough of a Sourdough-bread behaves, and what to do with it.", "Bakers.",
        [new("It rests in the oven.", 0, null), new("Salt slows it down.", 100, null), new("\uff21 long bake.", 200, null)], [], [], "p", "m", DateTimeOffset.UnixEpoch, 600);

    private static TagCount Tag(string name, int gists = 1) => new(name, TagRules.KeyOf(name), gists);

    /// <summary>Tags that have nothing to do with the gist, the first ones used most.</summary>
    private static IEnumerable<TagCount> Others(int count, int most = 2_000) => Enumerable.Range(0, count).Select(i => Tag($"other{i:0000}", most - i));

    private static IReadOnlyList<string> Shown(IEnumerable<TagCount> library) => new LibraryTags(library).For(Gist(), Title);

    [Fact]
    public void All_tags_are_shown_while_they_are_few_in_alphabetical_order()
    {
        Assert.Empty(Shown([]));
        Assert.Equal(["baking", "cycling", "high altitude"], Shown([Tag("high altitude"), Tag("baking", 9), Tag("cycling")]));

        var many = Shown(Others(LibraryTags.MaxShown));
        Assert.Equal(LibraryTags.MaxShown, many.Count);
        Assert.Equal(many.Order(StringComparer.Ordinal), many);
    }

    [Theory]
    [InlineData("sourdough")] // in the TL;DR, with a capital and a hyphen
    [InlineData("history of rye")] // in the title
    [InlineData("oven building")] // in a key point
    [InlineData("salt-water")]
    public void Of_many_tags_those_with_a_word_of_the_gist_or_its_title_come_first_also_when_they_are_hardly_used(string related)
    {
        var shown = Shown([.. Others(1_000), Tag(related)]);

        Assert.Equal(LibraryTags.MaxShown, shown.Count);
        Assert.Contains(related, shown);
        Assert.Contains("other0298", shown);
        Assert.DoesNotContain("other0299", shown);
    }

    [Theory]
    [InlineData("history of art")]
    [InlineData("the sea")]
    [InlineData("breadboards")] // no word of the gist, only the beginning of one
    public void Small_words_and_parts_of_words_make_no_tag_related(string name)
    {
        Assert.DoesNotContain(name, Shown([.. Others(1_000), Tag(name)]));
    }

    [Fact]
    public void The_others_are_the_most_used_ones_and_of_too_many_related_ones_too()
    {
        var unrelated = Shown(Others(1_000).Reverse());
        Assert.Equal(Enumerable.Range(0, LibraryTags.MaxShown).Select(i => $"other{i:0000}"), unrelated);

        var related = Shown(Enumerable.Range(0, 400).Select(i => Tag($"bread {i:000}", i)));
        Assert.Equal(Enumerable.Range(100, 300).Select(i => $"bread {i:000}"), related);
    }

    [Fact]
    public void The_same_library_gives_the_same_choice_in_whatever_order_it_is_read()
    {
        var library = Enumerable.Range(0, 1_000).Select(i => Tag($"tag{i:0000}", 1)).ToList();

        Assert.Equal(Shown(library), Shown(library.AsEnumerable().Reverse()));
        Assert.Equal("tag0299", Shown(library)[^1]);
    }

    [Fact]
    public void Of_two_spellings_the_one_that_more_gists_have_counts_and_then_the_first_in_the_alphabet()
    {
        var library = new LibraryTags([Tag("home baking", 2), Tag("home-baking", 3), Tag("log-book"), Tag("log book"), Tag("rye")]);

        Assert.Equal(["home-baking", "log book", "rye"], library.For(Gist(), null));
        Assert.Equal(["home-baking", "wheat", "log book"], library.Spell(["homebaking", "wheat", "logbook"]));
    }

    [Fact]
    public void Both_spellings_together_say_how_much_a_tag_is_used()
    {
        var shown = Shown([.. Others(300, most: 1_000), Tag("home baking", 400), Tag("home-baking", 400)]);

        Assert.Contains("home baking", shown);
        Assert.DoesNotContain("home-baking", shown);
        Assert.DoesNotContain("other0299", shown);
    }
}
