using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;
using Winnow.Core.Tags;
using static Winnow.Core.Tests.Search.SearchTestData;

namespace Winnow.Core.Tests.Search;

/// <summary>Finding by tags, and the tags that are offered for it (009 FR-010, FR-011).</summary>
public class TagsOnOfferTests
{
    private static ItemTexts Tagged(string id, params string[] tags) => Texts(id, "Title", gist: Gist(tags: tags));

    private static readonly LibraryIndex Library = IndexOf(
        Tagged("1", "baking", "bread"),
        Tagged("2", "baking", "sourdough", "bread"),
        Tagged("3", "glaciers"),
        Tagged("4"),
        Tagged("5", "baking", "high altitude"),
        Tagged("6"));

    private static Filter With(params string[] tags) => new([]) { TagKeys = [.. tags.Select(TagRules.KeyOf)] };

    private static string Ids(Found found) => string.Join(' ', found.Exact);

    private static string Offered(LibraryIndex index, Filter filter, string like = "") =>
        string.Join(", ", index.Offer(filter, TypedWords.Read(like)).Tags.Select(t => $"{t.Name} {t.Count}"));

    [Fact]
    public void All_of_the_chosen_tags_are_needed()
    {
        Assert.Equal("5 2 1", Ids(Library.Find(With("baking"))));
        Assert.Equal("2 1", Ids(Library.Find(With("baking", "bread"))));
        Assert.Equal("2", Ids(Library.Find(With("baking", "bread", "sourdough"))));
        Assert.Equal(string.Empty, Ids(Library.Find(With("baking", "glaciers"))));
        Assert.Equal(string.Empty, Ids(Library.Find(With("knitting"))));
        Assert.Equal(string.Empty, Ids(Library.Find(With("bak")))); // a tag is chosen as a whole
    }

    [Fact]
    public void Spaces_and_hyphens_make_no_other_tag()
    {
        var index = IndexOf(Tagged("1", "high-altitude"), Tagged("2", "high altitude"), Tagged("3", "high altitude"), Tagged("4", "highaltitude"));

        Assert.Equal("4 3 2 1", Ids(index.Find(With("High Altitude"))));
        Assert.Equal("high altitude 4", Offered(index, With())); // spelt as most gists have it
    }

    [Fact]
    public void Without_tags_are_the_gists_that_have_none_and_no_item_that_has_no_gist_yet()
    {
        ItemTexts[] items = [Tagged("1", "baking"), Tagged("2"), Texts("3", "Failed"), Texts("4", "Being made", gist: Gist())];
        ItemStatus[] statuses = [ItemStatus.Done, ItemStatus.Done, ItemStatus.Failed, ItemStatus.Summarising];
        var index = LibraryIndex.Empty.With([.. items.Select((item, i) => State(item.Id, statuses[i]))], items.ToDictionary(i => i.Id));

        Assert.Equal("2", Ids(index.Find(new Filter([]) { Untagged = true })));
        Assert.Equal(1, index.Offer(new Filter([]), []).Untagged);
        Assert.Equal("4 3 2 1", Ids(index.Find(new Filter([]))));
    }

    [Fact]
    public void The_tags_of_a_gist_that_is_still_being_made_count_for_nothing()
    {
        var item = Tagged("1", "baking");
        var index = LibraryIndex.Empty.With([State("1", ItemStatus.Summarising)], new Dictionary<string, ItemTexts> { ["1"] = item });

        Assert.Equal(string.Empty, Ids(index.Find(With("baking"))));
        Assert.Equal(string.Empty, Offered(index, With()));
    }

    [Fact]
    public void The_most_frequent_come_first_and_then_the_alphabet_whatever_the_accents()
    {
        Assert.Equal("baking 3, bread 2, glaciers 1, high altitude 1, sourdough 1", Offered(Library, With()));
        Assert.Equal("apples 1, ärzte 1, bees 1, école 1, elms 1", Offered(IndexOf(Tagged("1", "elms", "école", "bees", "ärzte", "apples")), With()));
    }

    [Fact]
    public void What_is_offered_and_its_numbers_are_those_of_the_gists_that_are_found()
    {
        Assert.Equal("baking 2, bread 2, sourdough 1", Offered(Library, With("bread")));
        Assert.Equal(0, Library.Offer(With("bread"), []).Untagged);
        Assert.Equal(2, Library.Offer(With(), []).Untagged);

        var untagged = Library.Offer(new Filter([]) { Untagged = true }, []);
        Assert.Empty(untagged.Tags);
        Assert.Equal(2, untagged.Untagged);

        var verdicts = new Dictionary<string, Verdict> { ["1"] = Verdict.Watch, ["3"] = Verdict.Watch, ["5"] = Verdict.Skip };
        var watched = Library.Offer(new Filter(TypedWords.Read("title")) { Verdicts = [Verdict.Watch] }, [], verdicts: verdicts);
        Assert.Equal(["baking", "bread", "glaciers"], watched.Tags.Select(t => t.Name));
        Assert.Equal(0, watched.Untagged);
    }

    [Theory]
    [InlineData("bru", "crème brûlée 1")]
    [InlineData("BRULEE", "crème brûlée 1")]
    [InlineData("alt high", "high altitude 1")]
    [InlineData("tude", "")]
    [InlineData("wifi", "wi-fi 1")]
    [InlineData("wi fi", "wi-fi 1")]
    [InlineData("c", "c# 1, crème brûlée 1")]
    [InlineData("c#", "c# 1")]
    [InlineData(" - ", "c# 1, crème brûlée 1, high altitude 1, wi-fi 1")]
    public void They_can_be_narrowed_by_the_rules_for_words(string like, string expected)
    {
        var index = IndexOf(Tagged("1", "crème brûlée", "high altitude", "wi-fi", "c#"), Tagged("2"));

        Assert.Equal(expected, Offered(index, With(), like));
        Assert.Equal(1, index.Offer(With(), TypedWords.Read(like)).Untagged); // what is typed is about tags, not about gists
    }
}
