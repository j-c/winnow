using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>After both resets nothing of the owner's taste is left in any table (003 SC-009), on every provider.</summary>
public abstract class TasteResetTests : IAsyncLifetime
{
    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => H = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    private async Task<(Item Item, Rating Rating)> RatedAsync(string video, string marker)
    {
        var now = H.Clock.GetUtcNow();
        var item = Item.Create(H.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", now);
        item.Claim("w", now.AddMinutes(5), now);
        item.SetVideoDetails(new VideoDetails($"{marker} title", $"{marker} maker", null, 600, null, null), now);
        item.BeginSummarising(now);
        item.Complete(now);
        await H.Repository.AddAsync(item, default);
        await H.Repository.SaveTranscriptAsync(Transcript.Create(item.Id, "en", TranscriptKind.Human, [new(0, 5, $"{marker} captions")]), default);
        await H.Repository.SaveGistAsync(Gist.Create(item.Id, "en", $"{marker} tldr", "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], [], "p", "m", now, 600), default);
        var taste = TasteText.Create("OWNERSTEXT", isOwners: true, now);
        var suggestion = Suggestion.Create(H.Ids.NewId(), item.Id, new VerdictDraft(Verdict.Watch, $"{marker} reason", false, [], "p", "m"), taste.Hash, [], now);
        await H.Taste.AddSuggestionAsync(suggestion, taste, default);
        var rating = Rating.Create(H.Ids.NewId(), item.Id, Verdict.Skip, suggestion.Id, now);
        rating.Explain([RatingReason.GistWasEnough], "OWNERSWORDS");
        await H.Taste.SaveRatingAsync(rating, isNew: true, default);
        H.Clock.Advance(TimeSpan.FromSeconds(1));
        return (item, rating);
    }

    /// <summary>Every value in every table of the model, as text.</summary>
    private async Task<string> EverythingAsync()
    {
        await using var db = await H.Factory.CreateDbContextAsync();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        var values = new List<string>();
        foreach (var table in db.Model.GetEntityTypes().Select(t => t.GetTableName()).OfType<string>().Distinct())
        {
            await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Table names come from the model.
            command.CommandText = $"SELECT * FROM \"{table}\"";
#pragma warning restore CA2100
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                values.AddRange(Enumerable.Range(0, reader.FieldCount).Select(i => Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? string.Empty));
            }
        }

        return string.Join('\n', values);
    }

    [Fact]
    public async Task SC009_After_both_resets_no_text_rating_or_deleted_gist_is_left_and_the_library_is()
    {
        await H.Taste.SaveDescriptionAsync(TasteDescription.Create("OWNERSTEXT", TasteText.Default, H.Clock.GetUtcNow()), default);
        await RatedAsync("aaaaaaaaaaa", "LIBRARY");
        var (deleted, _) = await RatedAsync("bbbbbbbbbbb", "DELETED");
        await H.Taste.RemoveKeepingRatingAsync(deleted.Id, H.Clock.GetUtcNow(), default);
        var before = await EverythingAsync();
        Assert.All(["OWNERSTEXT", "OWNERSWORDS", "DELETED captions"], text => Assert.Contains(text, before));

        await H.Taste.ForgetAllRatingsAsync(default);
        Assert.Contains("OWNERSTEXT", await EverythingAsync()); // one reset leaves the other alone
        await H.Taste.DeleteDescriptionAsync(default);

        var after = await EverythingAsync();
        Assert.All(["OWNERSTEXT", "OWNERSWORDS", "DELETED"], text => Assert.DoesNotContain(text, after));
        Assert.All(["LIBRARY title", "LIBRARY captions", "LIBRARY tldr", "LIBRARY reason"], text => Assert.Contains(text, after));
        Assert.Empty(await H.Taste.ListRatingIdsAsync(default));
    }

    [Fact]
    public async Task A_verdict_that_was_being_made_during_the_reset_does_not_bring_the_text_back()
    {
        await RatedAsync("aaaaaaaaaaa", "LIBRARY"); // made with a description of the owner's that is not there any more

        Assert.DoesNotContain("OWNERSTEXT", await EverythingAsync());
    }

    [Fact]
    public async Task Forgetting_one_rating_deletes_what_was_kept_of_its_deleted_gist_and_nothing_else()
    {
        var (deleted, first) = await RatedAsync("aaaaaaaaaaa", "DELETED");
        var (_, second) = await RatedAsync("bbbbbbbbbbb", "OTHER");
        var (there, third) = await RatedAsync("ccccccccccc", "LIBRARY");
        await H.Taste.RemoveKeepingRatingAsync(deleted.Id, H.Clock.GetUtcNow(), default);

        Assert.True(await H.Taste.ForgetRatingAsync(first.Id, default));
        Assert.True(await H.Taste.ForgetRatingAsync(third.Id, default));
        Assert.False(await H.Taste.ForgetRatingAsync(third.Id, default));

        Assert.DoesNotContain("DELETED", await EverythingAsync());
        Assert.NotNull(await H.Repository.GetGistAsync(there.Id, default));
        Assert.Equal([second.Id], await H.Taste.ListRatingIdsAsync(default));
    }

    [Fact]
    public async Task Pages_of_ratings_are_newest_first_and_keep_their_place_when_the_last_one_shown_is_gone()
    {
        var ratings = new List<Rating>();
        for (var i = 0; i < 5; i++)
        {
            ratings.Add((await RatedAsync($"video{i:000000}", "X")).Rating);
        }

        // Rated again: it moves to the front. Two at the same moment have a fixed order.
        ratings[1].Rate(Verdict.Watch, null, H.Clock.GetUtcNow());
        ratings[3].Rate(Verdict.Watch, null, H.Clock.GetUtcNow());
        await H.Taste.SaveRatingAsync(ratings[1], isNew: false, default);
        await H.Taste.SaveRatingAsync(ratings[3], isNew: false, default);
        string[] expected = [ratings[3].Id, ratings[1].Id, ratings[4].Id, ratings[2].Id, ratings[0].Id];

        var first = await H.Taste.ListRatedPageAsync(null, 3, default);
        Assert.Equal(expected[..3], first.Select(r => r.Rating.Id));
        Assert.Equal(expected, await H.Taste.ListRatingIdsAsync(default));

        var middle = new RatingCursor(first[0].Rating.RatedAt, first[0].Rating.Id);
        Assert.Equal(expected[1..3], (await H.Taste.ListRatedPageAsync(middle, 2, default)).Select(r => r.Rating.Id));

        var last = first[^1].Rating;
        await H.Taste.ForgetRatingAsync(last.Id, default);
        Assert.Equal(expected[3..], (await H.Taste.ListRatedPageAsync(new RatingCursor(last.RatedAt, last.Id), 3, default)).Select(r => r.Rating.Id));
    }

    [Fact]
    public async Task Only_when_asked_to_the_watched_mark_of_a_deleted_gist_changes()
    {
        var (item, rating) = await RatedAsync("aaaaaaaaaaa", "X");
        await H.Taste.RemoveKeepingRatingAsync(item.Id, H.Clock.GetUtcNow(), default);

        Assert.False(await H.Repository.SetWatchedAsync(item.Id, H.Clock.GetUtcNow(), default));
        Assert.True(await H.Repository.SetWatchedAsync(item.Id, H.Clock.GetUtcNow(), default, evenIfRemoved: true));

        Assert.NotNull((await H.Taste.ListRatedAsync([rating.Id], default)).Single().Item.WatchedAt);
    }
}

[Trait("Category", "Persistence")]
public class SqliteTasteResetTests : TasteResetTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public class PostgresTasteResetTests : TasteResetTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
