using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>Ratings, the watched mark, and what stays of a deleted gist (003 FR-003, FR-005, FR-008, FR-009), on every provider.</summary>
public abstract class RatingPersistenceTests : IAsyncLifetime
{
    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => H = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    private DateTimeOffset Now => H.Clock.GetUtcNow();

    private Item NewItem(string video, bool done = true)
    {
        H.Clock.Advance(TimeSpan.FromMilliseconds(5));
        var item = Item.Create(H.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}?si=tracking", Now);
        if (done)
        {
            item.Claim("w", Now.AddMinutes(5), Now);
            item.SetVideoDetails(new VideoDetails("Title", "Channel", "https://www.youtube.com/@chan", 600, "https://i.ytimg.com/x.jpg", new DateOnly(2026, 3, 4)), Now);
            item.BeginSummarising(Now);
            item.Complete(Now);
        }

        return item;
    }

    private async Task<Suggestion> SuggestAsync(string itemId, string reason)
    {
        H.Clock.Advance(TimeSpan.FromMilliseconds(5));
        var taste = TasteText.Create("text", false, Now);
        var suggestion = Suggestion.Create(H.Ids.NewId(), itemId, new VerdictDraft(Verdict.Skim, reason, false, [new(JumpTarget.KeyPoint, 1)], "main", "m"), taste.Hash, [], Now);
        await H.Taste.AddSuggestionAsync(suggestion, taste, default);
        return suggestion;
    }

    /// <summary>A finished item with captions, gist, two suggestions, a model call, and a rating of the first suggestion.</summary>
    private async Task<(Item Item, Suggestion Answered, Rating Rating)> RatedAsync(string video)
    {
        var item = NewItem(video);
        await H.Repository.AddAsync(item, default);
        await H.Repository.SaveTranscriptAsync(Transcript.Create(item.Id, "en", TranscriptKind.Human, [new(0, 5, "words")]), default);
        var gist = Gist.Create(item.Id, "en", "tldr", "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], [], "p", "m", Now, 600);
        gist.SetTags(["rye bread", "baking"]);
        await H.Repository.SaveGistAsync(gist, default);
        var answered = await SuggestAsync(item.Id, "answered");
        await SuggestAsync(item.Id, "later");
        await H.Recorder.RecordAsync(new LlmCallRecord { Id = H.Ids.NewId(), ItemId = item.Id, Task = "gist", Provider = "p", Model = "m", LatencyMs = 1, Outcome = LlmCallOutcome.Success, CreatedAt = Now }, default);
        var rating = Rating.Create(H.Ids.NewId(), item.Id, Verdict.Skip, answered.Id, Now);
        rating.Explain([RatingReason.EntertainmentOnly, RatingReason.GistWasEnough], "Zu lang – „ehrlich“");
        await H.Taste.SaveRatingAsync(rating, isNew: true, default);
        return (item, answered, rating);
    }

    [Fact]
    public async Task A_rating_round_trips_changes_and_goes()
    {
        var (item, _, rating) = await RatedAsync("aaaaaaaaaaa");

        Assert.Equivalent(rating, await H.Taste.GetRatingAsync(item.Id, default), strict: true);

        rating.Rate(Verdict.Watch, null, Now.AddDays(1));
        rating.Explain([], null);
        await H.Taste.SaveRatingAsync(rating, isNew: false, default);
        Assert.Equivalent(rating, (await H.Taste.GetRatingsAsync([item.Id, "01JD0000000000000000000000"], default)).Values.Single(), strict: true);

        Assert.True(await H.Taste.DeleteRatingAsync(item.Id, default));
        Assert.False(await H.Taste.DeleteRatingAsync(item.Id, default));
        Assert.Null(await H.Taste.GetRatingAsync(item.Id, default));
    }

    [Fact]
    public async Task Two_first_ratings_at_the_same_moment_are_one_rating_with_the_later_word()
    {
        var item = NewItem("aaaaaaaaaaa");
        await H.Repository.AddAsync(item, default);
        await H.Taste.SaveRatingAsync(Rating.Create(H.Ids.NewId(), item.Id, Verdict.Skip, null, Now), isNew: true, default);
        var second = Rating.Create(H.Ids.NewId(), item.Id, Verdict.Watch, null, Now.AddSeconds(1));
        second.Explain([RatingReason.NeededTheDetail], "both");

        await H.Taste.SaveRatingAsync(second, isNew: true, default);

        var stored = await H.Taste.GetRatingAsync(item.Id, default);
        Assert.Equal((Verdict.Watch, "both", Now.AddSeconds(1)), (stored!.Verdict, stored.Words, stored.RatedAt));
        await using var db = await H.Factory.CreateDbContextAsync();
        Assert.Equal(1, await db.Ratings.CountAsync());
        await Assert.ThrowsAsync<DbUpdateException>(() => H.Taste.SaveRatingAsync(Rating.Create(H.Ids.NewId(), "01JD0000000000000000000000", Verdict.Skip, null, Now), true, default));
    }

    [Fact]
    public async Task The_watched_mark_keeps_its_first_time_and_no_other_update_undoes_it()
    {
        var item = NewItem("aaaaaaaaaaa");
        await H.Repository.AddAsync(item, default);
        var heldByWorker = (await H.Repository.GetAsync(item.Id, default))!;

        Assert.True(await H.Repository.SetWatchedAsync(item.Id, Now, default));
        Assert.True(await H.Repository.SetWatchedAsync(item.Id, Now.AddHours(1), default));
        heldByWorker.RequestSuggestion(Now);
        await H.Repository.UpdateAsync(heldByWorker, default);

        var stored = (await H.Repository.GetAsync(item.Id, default))!;
        Assert.Equal((Now, SuggestionState.Pending), (stored.WatchedAt, stored.SuggestionState));
        Assert.True(await H.Repository.SetWatchedAsync(item.Id, null, default));
        Assert.Null((await H.Repository.GetAsync(item.Id, default))!.WatchedAt);
        Assert.False(await H.Repository.SetWatchedAsync("01JD0000000000000000000000", Now, default));
    }

    [Fact]
    public async Task A_deleted_gist_whose_rating_is_kept_is_found_by_nothing_that_does_not_ask_for_it()
    {
        var (item, _, _) = await RatedAsync("aaaaaaaaaaa");
        var pending = (await H.Repository.GetAsync(item.Id, default))!;
        pending.RequestSuggestion(Now);
        await H.Repository.UpdateAsync(pending, default);
        pending.RequestReprocessing(Now);
        Assert.True(await H.Repository.RequestReprocessingAsync(pending, default));

        Assert.True(await H.Taste.RemoveKeepingRatingAsync(item.Id, Now, default));

        Assert.Null(await H.Repository.GetAsync(item.Id, default));
        Assert.Null(await H.Repository.GetByVideoIdAsync("aaaaaaaaaaa", default));
        Assert.Empty(await H.Repository.ListNewestFirstAsync(null, 10, default));
        Assert.False(await H.Repository.SetWatchedAsync(item.Id, Now, default));
        Assert.False(await H.Repository.DeleteAsync(item.Id, default));
        Assert.Null(await H.Queue.ClaimNextAsync("w", TimeSpan.FromMinutes(1), default));
        Assert.Null(await H.Queue.ClaimNextSuggestionAsync("w", TimeSpan.FromMinutes(1), default));
        Assert.Null(await H.Queue.ClaimNextReprocessingAsync("w", TimeSpan.FromMinutes(1), default));
        await using (var db = await H.Factory.CreateDbContextAsync())
        {
            Assert.Equal(ReprocessState.None, (await db.Items.IgnoreQueryFilters().AsNoTracking().SingleAsync()).ReprocessState);
        }

        Assert.Null(await H.Queue.GetNextDueAtAsync(H.Clock.GetUtcNow(), default));
        Assert.False(await H.Taste.RemoveKeepingRatingAsync(item.Id, Now, default));
    }

    [Fact]
    public async Task What_can_calibrate_a_verdict_stays_and_the_rest_goes()
    {
        var (item, answered, _) = await RatedAsync("aaaaaaaaaaa");

        await H.Taste.RemoveKeepingRatingAsync(item.Id, Now, default);

        await using var db = await H.Factory.CreateDbContextAsync();
        var kept = await db.Items.IgnoreQueryFilters().AsNoTracking().SingleAsync();
        Assert.Equal(("Title", "Channel", "https://www.youtube.com/@chan", 600), (kept.Title, kept.ChannelName, kept.ChannelUrl, kept.DurationSeconds));
        Assert.Equal(Now, kept.RemovedAt);
        Assert.Equal("https://www.youtube.com/watch?v=aaaaaaaaaaa", kept.SubmittedUrl);
        Assert.Null(kept.ThumbnailUrl);
        Assert.Null(kept.PublishedAt);
        Assert.NotNull(await H.Repository.GetGistAsync(item.Id, default));
        Assert.NotNull(await H.Repository.GetTranscriptAsync(item.Id, default));
        Assert.NotNull(await H.Taste.GetRatingAsync(item.Id, default));
        Assert.NotNull(await H.Taste.GetSuggestionByIdAsync(answered.Id, default));
        Assert.Null((await db.LlmCalls.AsNoTracking().SingleAsync()).ItemId);
    }

    [Fact]
    public async Task The_tags_go_although_the_gist_stays_for_the_rating()
    {
        var (item, _, _) = await RatedAsync("aaaaaaaaaaa");
        var (other, _, _) = await RatedAsync("bbbbbbbbbbb");

        await H.Taste.RemoveKeepingRatingAsync(item.Id, Now, default);

        Assert.Empty((await H.Repository.GetGistAsync(item.Id, default))!.Tags);
        Assert.Equal(["rye bread", "baking"], (await H.Repository.GetGistAsync(other.Id, default))!.Tags.Select(t => t.Name));
    }

    [Fact]
    public async Task An_item_that_is_not_rated_is_not_kept()
    {
        var item = NewItem("aaaaaaaaaaa");
        await H.Repository.AddAsync(item, default);

        Assert.False(await H.Taste.RemoveKeepingRatingAsync(item.Id, Now, default));
        Assert.NotNull(await H.Repository.GetAsync(item.Id, default));
    }

    [Fact]
    public async Task The_same_video_can_be_kept_once_and_be_in_the_library_once()
    {
        var (first, _, _) = await RatedAsync("aaaaaaaaaaa");
        await H.Taste.RemoveKeepingRatingAsync(first.Id, Now, default);

        await H.Repository.AddAsync(NewItem("aaaaaaaaaaa", done: false), default);

        await Assert.ThrowsAsync<DuplicateItemException>(() => H.Repository.AddAsync(NewItem("aaaaaaaaaaa", done: false), default));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_new_item_takes_over_the_kept_rating_and_the_old_one_is_gone_for_good(bool withNewSuggestion)
    {
        var (first, answered, rating) = await RatedAsync("aaaaaaaaaaa");
        await H.Repository.SetWatchedAsync(first.Id, Now, default);
        var watchedAt = Now;
        await H.Taste.RemoveKeepingRatingAsync(first.Id, Now, default);
        var second = NewItem("aaaaaaaaaaa");
        await H.Repository.AddAsync(second, default);
        if (withNewSuggestion)
        {
            await SuggestAsync(second.Id, "new gist");
        }

        await H.Taste.AdoptKeptRatingAsync(second.Id, "aaaaaaaaaaa", default);

        var adopted = await H.Taste.GetRatingAsync(second.Id, default);
        Assert.Equal((rating.Id, Verdict.Skip, answered.Id), (adopted!.Id, adopted.Verdict, adopted.SuggestionId));
        Assert.Equal(watchedAt, (await H.Repository.GetAsync(second.Id, default))!.WatchedAt);

        // What Winnow said about the earlier gist is never shown as its word on the new one, least of all when the new verdict failed.
        var current = await H.Taste.GetSuggestionAsync(second.Id, default);
        Assert.Equal(withNewSuggestion ? "new gist" : null, current?.Reason);
        Assert.Equal(withNewSuggestion ? 1 : 0, (await H.Taste.GetSuggestionsAsync([second.Id], default)).Count);
        Assert.True((await H.Taste.GetSuggestionByIdAsync(answered.Id, default))!.OfEarlierGist);

        await using var db = await H.Factory.CreateDbContextAsync();
        Assert.Equal(1, await db.Items.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await db.Transcripts.CountAsync());
        Assert.Equal(withNewSuggestion ? 2 : 1, await db.Suggestions.CountAsync());
    }

    [Fact]
    public async Task Without_a_kept_rating_there_is_nothing_to_take_over()
    {
        var item = NewItem("aaaaaaaaaaa");
        await H.Repository.AddAsync(item, default);

        await H.Taste.AdoptKeptRatingAsync(item.Id, "aaaaaaaaaaa", default);

        Assert.Null(await H.Taste.GetRatingAsync(item.Id, default));
        Assert.NotNull(await H.Repository.GetAsync(item.Id, default));
    }

    [Fact]
    public async Task Rated_items_are_listed_with_what_they_were_given_on_also_when_their_gist_was_deleted()
    {
        var (kept, _, keptRating) = await RatedAsync("aaaaaaaaaaa");
        var (there, answered, rating) = await RatedAsync("bbbbbbbbbbb");
        await H.Repository.AddAsync(NewItem("ccccccccccc"), default);
        await H.Taste.RemoveKeepingRatingAsync(kept.Id, Now, default);

        var all = await H.Taste.ListRatedAsync(null, default);
        var one = Assert.Single(await H.Taste.ListRatedAsync([rating.Id, "01JD0000000000000000000000"], default));

        Assert.Equal(new[] { keptRating.Id, rating.Id }.Order(), all.Select(r => r.Rating.Id).Order());
        Assert.NotNull(all.Single(r => r.Rating.Id == keptRating.Id).Item.RemovedAt);
        Assert.Equal((there.Id, answered.Id, 3), (one.Item.Id, one.Answered!.Id, one.Gist.KeyPoints.Count));
        Assert.Empty(await H.Taste.ListRatedAsync([], default));
    }

    [Fact]
    public async Task The_owners_description_is_one_replaced_and_deleted_with_every_text_they_wrote()
    {
        Assert.Null(await H.Taste.GetDescriptionAsync(default));
        var item = NewItem("aaaaaaaaaaa");
        await H.Repository.AddAsync(item, default);
        await H.Taste.SaveDescriptionAsync(TasteDescription.Create("first", "default", Now), default);
        foreach (var (text, own) in new[] { ("default", false), ("mine", true) })
        {
            var taste = TasteText.Create(text, own, Now);
            await H.Taste.AddSuggestionAsync(Suggestion.Create(H.Ids.NewId(), item.Id, new VerdictDraft(Verdict.Watch, "r", false, [], "p", "m"), taste.Hash, [], Now), taste, default);
        }

        await H.Taste.SaveDescriptionAsync(TasteDescription.Create("Zweite ✓", "default", Now.AddDays(1)), default);

        var stored = await H.Taste.GetDescriptionAsync(default);
        Assert.Equal(("Zweite ✓", TasteText.HashOf("default"), Now.AddDays(1)), (stored!.Text, stored.EditedFromDefaultHash, stored.UpdatedAt));

        await H.Taste.DeleteDescriptionAsync(default);
        Assert.Null(await H.Taste.GetDescriptionAsync(default));
        Assert.Null(await H.Taste.GetTasteTextAsync(TasteText.HashOf("mine"), default));
        Assert.NotNull(await H.Taste.GetTasteTextAsync(TasteText.HashOf("default"), default));
        Assert.Equal(TasteText.HashOf("mine"), (await H.Taste.GetSuggestionAsync(item.Id, default))!.TasteHash);
    }

    [Fact]
    public async Task Deleting_an_item_for_good_takes_its_rating_and_suggestions_with_it()
    {
        var (item, _, _) = await RatedAsync("aaaaaaaaaaa");

        await H.Repository.DeleteAsync(item.Id, default);

        await using var db = await H.Factory.CreateDbContextAsync();
        Assert.Equal((0, 0), (await db.Ratings.CountAsync(), await db.Suggestions.CountAsync()));
    }
}

[Trait("Category", "Persistence")]
public class SqliteRatingPersistenceTests : RatingPersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public class PostgresRatingPersistenceTests : RatingPersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
