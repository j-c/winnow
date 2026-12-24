using Winnow.Core.Taste;
using static Winnow.TestSupport.RatedItems;

namespace Winnow.Core.Tests.Taste;

/// <summary>Which ratings a verdict is given (003 FR-019, FR-020).</summary>
public class RatingSelectorTests
{
    private static string[] Ids(IEnumerable<RatedItem> rated) => [.. rated.Select(r => r.Item.Id)];

    [Fact]
    public void Up_to_the_limit_all_are_used_newest_first_except_the_items_own()
    {
        var item = FinishedItem("own");
        RatedItem[] ratings = [Rated("old", day: 1), Rated("own", day: 5), Rated("new", day: 9), Rated("mid", day: 4)];

        Assert.Equal(["new", "mid", "old"], Ids(RatingSelector.Select(item, ratings, 3)));
    }

    [Fact]
    public void Beyond_the_limit_the_same_maker_comes_first_then_a_similar_length_then_the_newest()
    {
        var item = FinishedItem("item", channel: "Maker", seconds: 1200);
        RatedItem[] ratings =
        [
            Rated("maker-old", day: 1, channel: "MAKER", seconds: 60),
            Rated("half", day: 2, channel: "x", seconds: 600),
            Rated("twice", day: 3, channel: "x", seconds: 2400),
            Rated("too-short", day: 8, channel: "x", seconds: 599),
            Rated("too-long", day: 9, channel: "x", seconds: 2401),
        ];

        Assert.Equal(["maker-old"], Ids(RatingSelector.Select(item, ratings, 1)));
        Assert.Equal(["twice", "maker-old"], Ids(RatingSelector.Select(item, ratings, 2)));
        Assert.Equal(["twice", "half", "maker-old"], Ids(RatingSelector.Select(item, ratings, 3)));
        Assert.Equal(["too-long", "twice", "half", "maker-old"], Ids(RatingSelector.Select(item, ratings, 4)));
    }

    [Fact]
    public void A_makers_link_decides_where_both_are_known_and_otherwise_the_name()
    {
        var item = FinishedItem("item", channel: "Same name", channelUrl: "https://example.com/a", seconds: null);
        RatedItem[] ratings =
        [
            Rated("other-link", day: 9, channel: "Same name", channelUrl: "https://example.com/b", seconds: null),
            Rated("same-link", day: 1, channel: "Renamed", channelUrl: "https://example.com/a", seconds: null),
            Rated("only-name", day: 2, channel: "same NAME", seconds: null),
        ];

        Assert.Equal(["only-name", "same-link"], Ids(RatingSelector.Select(item, ratings, 2)));
    }

    [Fact]
    public void An_unknown_maker_or_length_is_similar_to_nothing()
    {
        var item = FinishedItem("item", channel: null, seconds: null);
        RatedItem[] ratings = [Rated("a", day: 1, channel: null, seconds: null), Rated("b", day: 2, channel: null, seconds: 600), Rated("c", day: 3)];

        Assert.Equal(["c", "b"], Ids(RatingSelector.Select(item, ratings, 2)));
        Assert.Equal(["c"], Ids(RatingSelector.Select(FinishedItem("x", channel: "z", seconds: 600), [Rated("a", day: 1, channel: "q", seconds: null), Rated("c", day: 0)], 1)));
    }

    [Fact]
    public void The_same_ratings_in_any_order_give_the_same_choice()
    {
        var item = FinishedItem("item");
        var ratings = Enumerable.Range(0, 40).Select(i => Rated($"r{i:00}", day: i % 5, channel: i % 7 == 0 ? "A channel" : "x", seconds: 100 * i)).ToList();
        var expected = Ids(RatingSelector.Select(item, ratings, 30));

        for (var seed = 0; seed < 5; seed++)
        {
            Assert.Equal(expected, Ids(RatingSelector.Select(item, ratings.OrderBy(r => HashCode.Combine(seed, r.Item.Id)), 30)));
        }
    }
}
