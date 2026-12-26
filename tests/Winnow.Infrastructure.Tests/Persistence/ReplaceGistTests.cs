using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>A new gist in place of an old one (specs/005-gist-tags/data-model.md, "Replacing a gist"), on every provider: all of it or nothing.</summary>
public abstract class ReplaceGistTests : IAsyncLifetime
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    private PersistenceHarness _db = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => _db = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await _db.DisposeAsync();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTimeOffset Now => _db.Clock.GetUtcNow();

    private Gist MakeGist(string itemId, string tldr, params string[] tags)
    {
        var gist = Gist.Create(itemId, "en", tldr, "who", [new(tldr + " a", 0, null), new(tldr + " b", 100, null), new(tldr + " c", 200, null)], [], [], "p", "m", Now, 600);
        gist.SetTags(tags);
        return gist;
    }

    private Suggestion Suggest(string itemId, string reason) =>
        Suggestion.Create(_db.Ids.NewId(), itemId, new VerdictDraft(Verdict.Skim, reason, false, [new(JumpTarget.KeyPoint, 2)], "main", "m"), TasteText.Create("text", false, Now).Hash, [], Now);

    /// <summary>A finished, rated and watched item with captions, gist, tags and suggestion, whose reprocessing "w1" has claimed.</summary>
    private async Task<Item> ClaimedAsync()
    {
        _db.Clock.Advance(TimeSpan.FromMilliseconds(5));
        var video = _db.NextVideoId();
        var item = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", Now);
        item.Claim("w", Now.AddMinutes(5), Now);
        item.BeginSummarising(Now);
        item.Complete(Now);
        await _db.Repository.AddAsync(item, Ct);
        await _db.Repository.SaveTranscriptAsync(Transcript.Create(item.Id, "en", TranscriptKind.Human, [new(0, 5, "words")]), Ct);
        await _db.Repository.SaveGistAsync(MakeGist(item.Id, "old", "old tag", "baking"), Ct);
        var suggestion = Suggest(item.Id, "The old reason.");
        await _db.Taste.AddSuggestionAsync(suggestion, TasteText.Create("text", false, Now), Ct);
        await _db.Taste.SaveRatingAsync(Rating.Create(_db.Ids.NewId(), item.Id, Verdict.Watch, suggestion.Id, Now), isNew: true, Ct);
        await _db.Repository.SetWatchedAsync(item.Id, Now, Ct);
        item.RequestReprocessing(Now);
        await _db.Repository.RequestReprocessingAsync(item, Ct);
        _db.Clock.Advance(TimeSpan.FromMinutes(1));
        return (await _db.Queue.ClaimNextReprocessingAsync("w1", Lease, Ct))!;
    }

    private Task<bool> ReplaceAsync(Item item, Gist gist, Suggestion suggestion, string worker = "w1")
    {
        item.FinishReprocessing(Now);
        return _db.Repository.ReplaceGistAsync(item, worker, gist, suggestion, Ct);
    }

    /// <summary>Everything that is stored about an item, except the state of the reprocessing and the lease.</summary>
    private async Task<string> EverythingAsync(string id)
    {
        await using var db = await _db.Factory.CreateDbContextAsync(Ct);
        return JsonSerializer.Serialize(new
        {
            Gist = await _db.Repository.GetGistAsync(id, Ct),
            Suggestions = await db.Suggestions.AsNoTracking().Where(s => s.ItemId == id).OrderBy(s => s.Id).ToListAsync(Ct),
            Rating = await _db.Taste.GetRatingAsync(id, Ct),
            Transcript = await _db.Repository.GetTranscriptAsync(id, Ct),
            Item = await db.Items.IgnoreQueryFilters().AsNoTracking().Where(i => i.Id == id).Select(i => new { i.Title, i.CreatedAt, i.CompletedAt, i.WatchedAt, i.Status }).SingleOrDefaultAsync(Ct),
        });
    }

    [Fact]
    public async Task Gist_key_points_tags_and_suggestion_are_replaced_and_the_rest_stays()
    {
        var item = await ClaimedAsync();
        var other = await ClaimedAsync();
        var otherBefore = await EverythingAsync(other.Id);
        var (before, rating) = ((await _db.Repository.GetAsync(item.Id, Ct))!, (await _db.Taste.GetRatingAsync(item.Id, Ct))!);
        _db.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.True(await ReplaceAsync(item, MakeGist(item.Id, "new", "rye bread", "baking"), Suggest(item.Id, "The new reason.")));

        var gist = (await _db.Repository.GetGistAsync(item.Id, Ct))!;
        Assert.Equal(("new", "rye bread baking"), (gist.Tldr, string.Join(' ', gist.Tags.Select(t => t.Name))));
        Assert.Equal(["new a", "new b", "new c"], gist.KeyPoints.Select(k => k.Text));
        Assert.Equal("The new reason.", (await _db.Taste.GetSuggestionAsync(item.Id, Ct))!.Reason);
        Assert.Equal([("The old reason.", true), ("The new reason.", false)], (await _db.Taste.ListSuggestionsAsync(item.Id, Ct)).OrderBy(s => s.Id).Select(s => (s.Reason, s.OfEarlierGist)));

        var after = (await _db.Repository.GetAsync(item.Id, Ct))!;
        Assert.Equal((ReprocessState.None, null, null, Now), (after.ReprocessState, after.LeaseOwner, after.LeaseExpiresAt, after.UpdatedAt));
        Assert.Equal((before.CreatedAt, before.CompletedAt, before.WatchedAt, ItemStatus.Done), (after.CreatedAt, after.CompletedAt, after.WatchedAt, after.Status));
        Assert.NotNull(after.WatchedAt);
        Assert.Equivalent(rating, await _db.Taste.GetRatingAsync(item.Id, Ct), strict: true);
        Assert.NotNull(await _db.Repository.GetTranscriptAsync(item.Id, Ct));
        Assert.Equal(otherBefore, await EverythingAsync(other.Id));
        await using var db = await _db.Factory.CreateDbContextAsync(Ct);
        Assert.Equal((6, 4), (await db.KeyPoints.CountAsync(Ct), await db.GistTags.CountAsync(Ct)));
    }

    [Fact]
    public async Task It_can_be_replaced_again_and_again()
    {
        var item = await ClaimedAsync();
        await ReplaceAsync(item, MakeGist(item.Id, "second"), Suggest(item.Id, "second"));
        item.RequestReprocessing(Now);
        await _db.Repository.RequestReprocessingAsync(item, Ct);
        var again = (await _db.Queue.ClaimNextReprocessingAsync("w1", Lease, Ct))!;

        Assert.True(await ReplaceAsync(again, MakeGist(item.Id, "third", "baking"), Suggest(item.Id, "third")));

        Assert.Equal(("third", 1), ((await _db.Repository.GetGistAsync(item.Id, Ct))!.Tldr, (await _db.Repository.GetGistAsync(item.Id, Ct))!.Tags.Count));
        Assert.Equal("third", (await _db.Taste.GetSuggestionAsync(item.Id, Ct))!.Reason);
        Assert.Equal(2, (await _db.Taste.ListSuggestionsAsync(item.Id, Ct)).Count(s => s.OfEarlierGist));
    }

    [Fact]
    public async Task When_a_part_cannot_be_stored_everything_stays_as_it_was_and_it_is_still_to_be_done()
    {
        var item = await ClaimedAsync();
        var before = await EverythingAsync(item.Id);
        var existing = (await _db.Taste.GetSuggestionAsync(item.Id, Ct))!;
        var broken = Suggestion.Create(existing.Id, item.Id, new VerdictDraft(Verdict.Skip, "same id", false, [], "main", "m"), existing.TasteHash!, [], Now);

        await Assert.ThrowsAnyAsync<DbUpdateException>(() => ReplaceAsync(item, MakeGist(item.Id, "new", "rye bread"), broken));

        Assert.Equal(before, await EverythingAsync(item.Id));
        Assert.True((await _db.Repository.GetAsync(item.Id, Ct))!.IsReprocessing);
    }

    [Fact]
    public async Task Nothing_is_replaced_for_a_worker_that_does_not_hold_the_item_any_more()
    {
        var item = await ClaimedAsync();
        var before = await EverythingAsync(item.Id);
        _db.Clock.Advance(Lease);
        Assert.NotNull(await _db.Queue.ClaimNextReprocessingAsync("w2", Lease, Ct));

        Assert.False(await ReplaceAsync(item, MakeGist(item.Id, "new"), Suggest(item.Id, "new")));

        Assert.Equal(before, await EverythingAsync(item.Id));
        Assert.Equal("w2", (await _db.Repository.GetAsync(item.Id, Ct))!.LeaseOwner);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nothing_comes_back_for_an_item_that_was_deleted_or_removed_for_its_rating(bool ratingKept)
    {
        var item = await ClaimedAsync();
        Assert.True(await (ratingKept ? _db.Taste.RemoveKeepingRatingAsync(item.Id, Now, Ct) : _db.Repository.DeleteAsync(item.Id, Ct)));
        var before = await EverythingAsync(item.Id);

        Assert.False(await ReplaceAsync(item, MakeGist(item.Id, "new", "rye bread"), Suggest(item.Id, "new")));

        Assert.Equal(before, await EverythingAsync(item.Id));
        await using var db = await _db.Factory.CreateDbContextAsync(Ct);
        Assert.Equal((0, ratingKept ? 1 : 0), (await db.GistTags.CountAsync(Ct), await db.Gists.IgnoreQueryFilters().CountAsync(Ct)));
    }
}

[Trait("Category", "Persistence")]
public sealed class SqliteReplaceGistTests : ReplaceGistTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public sealed class PostgresReplaceGistTests : ReplaceGistTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
