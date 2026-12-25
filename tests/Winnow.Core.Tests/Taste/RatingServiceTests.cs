using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Ids;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Taste;

public class RatingServiceTests
{
    private readonly InMemoryItemRepository _items = new();
    private readonly InMemoryTasteRepository _taste = new();
    private readonly RecordingItemEvents _events = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private RatingService Service() => new(_items, _taste, _events, new UlidGenerator(TimeProvider.System), TimeProvider.System);

    private async Task<Item> AddAsync(string id, bool done = true)
    {
        var item = Item.Create(id, YouTubeVideoId.FromValue(id.PadRight(11, 'x')), "https://youtu.be/x", DateTimeOffset.UtcNow);
        if (done)
        {
            item.Claim("w", DateTimeOffset.UtcNow.AddMinutes(5), DateTimeOffset.UtcNow);
            item.BeginSummarising(DateTimeOffset.UtcNow);
            item.Complete(DateTimeOffset.UtcNow);
        }

        await _items.AddAsync(item, Ct);
        return item;
    }

    private Task SuggestAsync(string id, string itemId) => _taste.AddSuggestionAsync(
        Suggestion.Create(id, itemId, new VerdictDraft(Verdict.Watch, "reason", false, [], "p", "m"), "hash", [], DateTimeOffset.UtcNow), TasteText.Create("t", false, DateTimeOffset.UtcNow), Ct);

    private static RatingInput Input(Verdict verdict, string? suggestion = null, bool? watched = null) => new(verdict, [RatingReason.GistWasEnough], "words", suggestion, watched);

    [Fact]
    public async Task A_rating_points_at_the_suggestion_that_was_shown_and_not_at_a_newer_one()
    {
        await AddAsync("one");
        await SuggestAsync("01A", "one");
        await SuggestAsync("01B", "one");

        Assert.Equal(RateOutcome.Rated, await Service().RateAsync("one", Input(Verdict.Skip, "01A"), Ct));
        Assert.Equal("01A", _taste.Ratings["one"].SuggestionId);

        Assert.Equal(RateOutcome.Rated, await Service().RateAsync("one", Input(Verdict.Skip), Ct));
        Assert.Equal("01B", _taste.Ratings["one"].SuggestionId);
        Assert.Equal("words", _taste.Ratings["one"].Words);
    }

    [Fact]
    public async Task An_item_without_a_suggestion_can_be_rated()
    {
        await AddAsync("one");

        Assert.Equal(RateOutcome.Rated, await Service().RateAsync("one", Input(Verdict.Skim), Ct));

        Assert.Null(_taste.Ratings["one"].SuggestionId);
    }

    [Fact]
    public async Task Rating_again_changes_the_one_rating()
    {
        await AddAsync("one");
        await Service().RateAsync("one", Input(Verdict.Skim), Ct);
        var id = _taste.Ratings["one"].Id;

        await Service().RateAsync("one", new RatingInput(Verdict.Watch, [], null), Ct);

        var rating = Assert.Single(_taste.Ratings.Values);
        Assert.Equal((id, Verdict.Watch, null), (rating.Id, rating.Verdict, rating.Words));
        Assert.Empty(rating.Reasons);
    }

    [Fact]
    public async Task Refuses_unknown_and_unfinished_items_foreign_suggestions_and_too_many_words()
    {
        await AddAsync("one");
        await AddAsync("two");
        await AddAsync("new", done: false);
        await SuggestAsync("01A", "two");

        Assert.Equal(RateOutcome.NotFound, await Service().RateAsync("nope", Input(Verdict.Skip), Ct));
        Assert.Equal(RateOutcome.NotFinished, await Service().RateAsync("new", Input(Verdict.Skip), Ct));
        Assert.Equal(RateOutcome.Invalid, await Service().RateAsync("one", Input(Verdict.Skip, "01A"), Ct));
        Assert.Equal(RateOutcome.Invalid, await Service().RateAsync("one", Input(Verdict.Skip, "unknown"), Ct));
        Assert.Equal(RateOutcome.Invalid, await Service().RateAsync("one", Input(Verdict.Skip) with { Words = new string('x', 501) }, Ct));
        Assert.Empty(_taste.Ratings);
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    public async Task The_watched_mark_changes_only_when_the_rating_says_so(bool? watched, bool touched, bool marked)
    {
        await AddAsync("one");

        await Service().RateAsync("one", Input(Verdict.Skip, watched: watched), Ct);

        Assert.Equal(touched, _items.Watched.TryGetValue("one", out var at));
        Assert.Equal(marked, at is not null);
    }

    [Fact]
    public async Task Watching_is_no_rating_and_a_rating_can_be_taken_back()
    {
        await AddAsync("one");

        Assert.True(await Service().SetWatchedAsync("one", true, Ct));
        Assert.Empty(_taste.Ratings);
        Assert.False(await Service().RemoveAsync("one", Ct));

        await Service().RateAsync("one", Input(Verdict.Skip), Ct);
        Assert.True(await Service().RemoveAsync("one", Ct));
        Assert.False(await Service().RemoveAsync("nope", Ct));
        Assert.Empty(_taste.Ratings);
    }

    [Fact]
    public async Task Each_change_is_announced_once()
    {
        await AddAsync("one");

        await Service().RateAsync("one", Input(Verdict.Skip, watched: true), Ct);
        await Service().RateAsync("one", Input(Verdict.Watch), Ct);
        await Service().SetWatchedAsync("one", false, Ct);
        await Service().RemoveAsync("one", Ct);

        Assert.Equal(Enumerable.Repeat(new ItemChange("one", ItemChangeKind.Updated), 4), _events.Changes);
    }

    [Fact]
    public async Task Correcting_and_forgetting_a_rating_from_the_list_is_announced_for_a_gist_that_is_there()
    {
        await AddAsync("one");
        _taste.Rated.Add(RatedItems.Rated("one", suggested: null));
        _taste.Ratings["one"] = _taste.Rated[0].Rating;

        Assert.Equal(RateOutcome.Rated, await Service().CorrectAsync("r-one", new RatingInput(Verdict.Watch, [], null), Ct));
        Assert.True(await Service().ForgetAsync("r-one", Ct));

        Assert.Equal(Enumerable.Repeat(new ItemChange("one", ItemChangeKind.Updated), 2), _events.Changes);
    }

    [Fact]
    public async Task Nothing_is_announced_for_a_deleted_gist()
    {
        var rated = RatedItems.Rated("one", suggested: null);
        RatedItems.MarkRemoved(rated.Item, DateTimeOffset.UtcNow);
        _taste.Rated.Add(rated);
        _taste.Ratings["one"] = rated.Rating;

        Assert.Equal(RateOutcome.Rated, await Service().CorrectAsync("r-one", new RatingInput(Verdict.Watch, [], null, Watched: true), Ct));
        Assert.True(await Service().ForgetAsync("r-one", Ct));

        Assert.Empty(_events.Changes);
    }

    [Fact]
    public async Task Nothing_is_announced_when_nothing_changed()
    {
        await AddAsync("one");
        await AddAsync("new", done: false);

        await Service().RateAsync("nope", Input(Verdict.Skip), Ct);
        await Service().RateAsync("new", Input(Verdict.Skip), Ct);
        await Service().RateAsync("one", Input(Verdict.Skip, "unknown"), Ct);
        await Service().RateAsync("one", Input(Verdict.Skip) with { Words = new string('x', 501) }, Ct);
        Assert.False(await Service().RemoveAsync("one", Ct));
        Assert.False(await Service().SetWatchedAsync("nope", true, Ct));
        Assert.False(await Service().ForgetAsync("nope", Ct));
        Assert.Equal(RateOutcome.NotFound, await Service().CorrectAsync("nope", Input(Verdict.Skip), Ct));

        Assert.Empty(_events.Changes);
    }
}
