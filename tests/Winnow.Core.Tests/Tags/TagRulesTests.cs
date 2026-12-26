using Winnow.Core.Gists;
using Winnow.Core.Tags;

namespace Winnow.Core.Tests.Tags;

/// <summary>What a tag is, and when two are the same (005 data-model.md).</summary>
public class TagRulesTests
{
    [Theory]
    [InlineData("home baking", "homebaking")]
    [InlineData("home-baking", "homebaking")]
    [InlineData("Home  Baking", "homebaking")]
    [InlineData("home\u2013baking", "homebaking")]
    [InlineData("home\u2011baking", "homebaking")]
    [InlineData("home\u00adbaking", "homebaking")]
    [InlineData("\uff28\uff4f\uff4d\uff45 baking", "homebaking")]
    [InlineData("\ufb01eld recording", "fieldrecording")]
    [InlineData("home bakery", "homebakery")]
    [InlineData("c++", "c++")]
    [InlineData("caf\u00e9", "caf\u00e9")]
    [InlineData("cafe\u0301", "caf\u00e9")]
    [InlineData("cafe", "cafe")]
    [InlineData("\u00bd", "1\u20442")]
    [InlineData(" - ", "")]
    [InlineData("\u200b", "")]
    [InlineData("broken \ud800", "")]
    public void Spaces_hyphens_capitals_and_compatibility_forms_make_no_other_tag(string name, string key)
    {
        Assert.Equal(key, TagRules.KeyOf(name));
    }

    [Theory]
    [InlineData("bread")]
    [InlineData("black and white")]
    [InlineData("sourdough")]
    [InlineData("a23456789 b23456789 c234567890")]
    public void A_gist_takes_tags_that_keep_the_rules(string name)
    {
        var gist = NewGist();

        gist.SetTags(["baking", name]);

        Assert.Equal([("item-1", 1, "baking", "baking"), ("item-1", 2, name, TagRules.KeyOf(name))], gist.Tags.Select(t => (t.GistItemId, t.Ordinal, t.Name, t.Key)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData(" bread")]
    [InlineData("rye  bread")]
    [InlineData("Bread")]
    [InlineData("one two three four")]
    [InlineData("a23456789 b23456789 c2345678901")]
    [InlineData("\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd")]
    public void A_gist_refuses_a_tag_that_breaks_a_rule(string name)
    {
        var gist = NewGist();
        gist.SetTags(["baking"]);

        Assert.Throws<ArgumentException>(() => gist.SetTags([name]));
        Assert.Equal(["baking"], gist.Tags.Select(t => t.Name));
    }

    [Fact]
    public void A_gist_refuses_more_than_five_tags_and_the_same_one_twice()
    {
        var gist = NewGist();

        Assert.Throws<ArgumentException>(() => gist.SetTags(["a", "b", "c", "d", "e", "f"]));
        Assert.Throws<ArgumentException>(() => gist.SetTags(["home baking", "home-baking"]));
        Assert.Empty(gist.Tags);
    }

    [Fact]
    public void Three_to_five_good_tags_are_taken_in_their_order_and_put_in_lower_case()
    {
        Assert.Equal(("sourdough, nasa, caf\u00e9 culture", 0), Accept(" Sourdough ", "NASA", "Caf\u00e9\n Culture"));
        Assert.Equal(("a, b, c, d, e", 0), Accept("a", "b", "c", "d", "e"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    [InlineData("-")]
    [InlineData("\u200b")]
    [InlineData("a subject of four")]
    [InlineData("a23456789 b23456789 c2345678901")]
    [InlineData("\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd\u00bd")]
    [InlineData("broken \ud800")]
    [InlineData("Watch")]
    [InlineData("skim")]
    [InlineData("Skip")]
    [InlineData("video")]
    [InlineData("rye-bread")]
    public void A_tag_that_cannot_be_used_does_not_cost_the_others(string? bad)
    {
        Assert.Equal(("rye bread, baking", 1), Accept("rye bread", bad, "baking"));
    }

    [Theory]
    [InlineData("watchmaking")]
    [InlineData("video games")]
    [InlineData("skipping rope")]
    public void A_subject_that_only_contains_one_of_the_words_is_a_subject(string name)
    {
        Assert.Equal((name, 0), Accept(name));
    }

    [Fact]
    public void After_five_the_rest_goes_and_what_was_dropped_before_does_not_count_as_one_of_them()
    {
        Assert.Equal(("a, b, c, d, e", 3), Accept("a", "A", "video", "b", "c", "d", "e", "f"));
    }

    [Fact]
    public void One_tag_stays_one_tag_and_nothing_is_no_error()
    {
        Assert.Equal(("baking", 0), Accept("baking"));
        Assert.Equal(("", 2), Accept("video", ""));
        Assert.Equal(("", 0), Accept());
    }

    private static (string Names, int Dropped) Accept(params string?[] answer)
    {
        var names = TagRules.Accept(answer!);
        NewGist().SetTags(names);
        return (string.Join(", ", names), answer.Length - names.Count);
    }

    private static Gist NewGist() =>
        Gist.Create("item-1", "en", "tldr", "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], [], "p", "m", DateTimeOffset.UnixEpoch, 600);
}
