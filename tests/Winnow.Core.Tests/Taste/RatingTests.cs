using Winnow.Core.Gists;
using Winnow.Core.Taste;

namespace Winnow.Core.Tests.Taste;

/// <summary>data-model.md Rating.</summary>
public class RatingTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private static Rating Make() => Rating.Create("r1", "item", Verdict.Skip, "s1", T0);

    [Fact]
    public void A_new_rating_needs_only_a_verdict()
    {
        var rating = Make();

        Assert.Equal(("r1", "item", Verdict.Skip, "s1", T0), (rating.Id, rating.ItemId, rating.Verdict, rating.SuggestionId, rating.RatedAt));
        Assert.Empty(rating.Reasons);
        Assert.Null(rating.Words);
    }

    [Fact]
    public void A_reason_does_not_move_the_date_and_comes_only_once()
    {
        var rating = Make();

        rating.Explain([RatingReason.NotMyInterest, RatingReason.GistWasEnough, RatingReason.NotMyInterest], "  too long  ");

        Assert.Equal([RatingReason.GistWasEnough, RatingReason.NotMyInterest], rating.Reasons);
        Assert.Equal("too long", rating.Words);
        Assert.Equal(T0, rating.RatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_words_are_no_words(string? words)
    {
        var rating = Make();
        rating.Explain([], "something");

        rating.Explain([], words);

        Assert.Null(rating.Words);
    }

    [Fact]
    public void Words_have_a_limit()
    {
        var rating = Make();
        rating.Explain([], new string('x', 500) + " ");

        Assert.Equal(500, rating.Words!.Length);
        Assert.Throws<ArgumentException>(() => rating.Explain([], new string('x', 501)));
    }

    [Theory]
    [InlineData(Verdict.Skip, "s1", false)]
    [InlineData(Verdict.Watch, "s1", true)]
    [InlineData(Verdict.Skip, "s2", true)]
    public void Giving_the_same_verdict_on_the_same_suggestion_again_is_nothing_new(Verdict verdict, string suggestion, bool moves)
    {
        var rating = Make();

        rating.Rate(verdict, suggestion, T0.AddDays(1));

        Assert.Equal((verdict, suggestion), (rating.Verdict, rating.SuggestionId));
        Assert.Equal(moves ? T0.AddDays(1) : T0, rating.RatedAt);
    }
}
