using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Infrastructure.Persistence;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>An upgrade keeps what is there (specs/003-owner-taste/data-model.md, "Migrations"), on every provider.</summary>
public abstract class MigrationTests : IAsyncLifetime
{
    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => H = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    [Theory]
    [InlineData(V010Seed.Watch, Verdict.Watch, new int[0])]
    [InlineData(V010Seed.Skim, Verdict.Skim, new[] { 2, 3 })]
    [InlineData(V010Seed.Skip, Verdict.Skip, new int[0])]
    public async Task Every_verdict_of_v010_becomes_the_suggestion_of_its_item(string id, Verdict verdict, int[] marked)
    {
        var suggestion = await H.Taste.GetSuggestionAsync(id, default);

        Assert.NotNull(suggestion);
        Assert.Equal(verdict, suggestion.Verdict);
        Assert.Equal($"Why {verdict}.", suggestion.Reason);
        Assert.Equal(marked.Select(n => new JumpMark(JumpTarget.KeyPoint, n)), suggestion.JumpTo);
        Assert.False(suggestion.CloseCall);
        Assert.False(suggestion.WithAdditions);
        Assert.Null(suggestion.TasteHash);
        Assert.Empty(suggestion.RatingIds);
        Assert.Equal(("main", "model-x"), (suggestion.Provider, suggestion.Model));
        Assert.Equal(V010Seed.CreatedAt, suggestion.CreatedAt);
    }

    [Fact]
    public async Task Gists_and_items_of_v010_are_kept_and_say_that_their_additions_were_never_made()
    {
        await using var db = await H.Factory.CreateDbContextAsync();
        Assert.Equal(5, await db.Items.CountAsync());
        Assert.Equal(3, await db.Gists.CountAsync());
        Assert.Equal(9, await db.KeyPoints.CountAsync());

        var gist = await H.Repository.GetGistAsync(V010Seed.Skim, default);
        Assert.Equal("The TL;DR.", gist!.Tldr);
        Assert.Equal(["Point 1", "Point 2", "Point 3"], gist.KeyPoints.Select(k => k.Text));
        Assert.Null(gist.Additions);
        Assert.All(await db.Items.AsNoTracking().ToListAsync(), i => Assert.Equal(SuggestionState.Ready, i.SuggestionState));
    }

    [Fact]
    public async Task Model_calls_of_v010_are_kept_with_their_item_and_belong_to_no_check()
    {
        await using var db = await H.Factory.CreateDbContextAsync();

        var call = Assert.Single(await db.LlmCalls.ToListAsync());

        Assert.Equal((V010Seed.Call, V010Seed.Skip, null, 1000, 200), (call.Id, call.ItemId, call.CheckId, call.InputTokens, call.OutputTokens));
    }

    [Fact]
    public async Task A_rating_given_before_the_later_migrations_is_kept_with_what_it_answers()
    {
        var rated = Assert.Single(await H.Taste.ListRatedAsync(null, default));

        Assert.Equal((V010Seed.Rating, Verdict.Watch, "my words"), (rated.Rating.Id, rated.Rating.Verdict, rated.Rating.Words));
        Assert.Equal([RatingReason.NeededTheDetail], rated.Rating.Reasons);
        Assert.Equal("Why Skip.", rated.Answered!.Reason);
        Assert.Equal(3, rated.Gist.KeyPoints.Count);
    }

    [Fact]
    public async Task A_later_suggestion_is_newer_than_the_one_that_was_moved()
    {
        var draft = new VerdictDraft(Verdict.Watch, "Now worth it.", false, [], "main", "model-y");
        var taste = TasteText.Create("text", false, H.Clock.GetUtcNow());
        await H.Taste.AddSuggestionAsync(Suggestion.Create(H.Ids.NewId(), V010Seed.Skip, draft, taste.Hash, [], H.Clock.GetUtcNow()), taste, default);

        Assert.Equal("Now worth it.", (await H.Taste.GetSuggestionAsync(V010Seed.Skip, default))!.Reason);
    }
}

[Trait("Category", "Persistence")]
public class SqliteMigrationTests : MigrationTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal", V010Seed.CreateAsync);
}

[Trait("Category", "Persistence")]
public class PostgresMigrationTests : MigrationTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!, V010Seed.CreateAsync);
    }
}

/// <summary>
/// Spec 004 SC-009, spec 005 FR-022b: an upgrade from v0.2.1 up to v0.4.0, which store the same, adds what tags need and keeps everything.
/// </summary>
public abstract class UpgradeFromV021Tests : IAsyncLifetime
{
    private readonly Dictionary<string, string[]> _columns = [];
    private List<string> _before = [];
    private IEnumerable<string> _pending = [];

    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => H = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    protected async Task SeedAsync(IDbContextFactory<WinnowDbContext> factory)
    {
        await V021Seed.CreateAsync(factory);
        await using var db = await factory.CreateDbContextAsync();
        _pending = await db.Database.GetPendingMigrationsAsync();
        _before = await V021Seed.ReadEverythingAsync(factory, _columns);
    }

    [Fact]
    public async Task SC009_One_migration_is_needed_and_every_row_keeps_every_value()
    {
        var migration = Assert.Single(_pending);
        Assert.EndsWith("_Tags", migration);
        Assert.All(V021Seed.Tables, table => Assert.Contains(_before, row => row.StartsWith(table + ": ", StringComparison.Ordinal)));

        Assert.Equal(_before, (await V021Seed.ReadEverythingAsync(H.Factory, _columns)).Where(row => !row.Contains(migration, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Older_gists_have_no_tags_and_nothing_is_reprocessed_unasked()
    {
        await using var db = await H.Factory.CreateDbContextAsync();

        Assert.Empty(await db.GistTags.ToListAsync());
        Assert.Empty((await H.Repository.GetGistAsync(V021Seed.Full, default))!.Tags);
        var items = await db.Items.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        Assert.Equal(3, items.Count);
        Assert.All(items, i => Assert.Equal((ReprocessState.None, null, 0, null), (i.ReprocessState, i.ReprocessFailure, i.ReprocessAttempts, i.ReprocessAfter)));
        Assert.Null(await H.Queue.GetNextDueAtAsync(H.Clock.GetUtcNow(), default));
    }

    [Fact]
    public async Task SC009_The_library_the_gist_and_the_transcript_are_read()
    {
        Assert.Equal([V021Seed.Failed, V021Seed.Full], (await H.Repository.ListNewestFirstAsync(null, 10, default)).Select(i => i.Id));
        var item = (await H.Repository.GetAsync(V021Seed.Full, default))!;
        Assert.Equal(("Title of v021full001", V021Seed.At, SuggestionState.Ready), (item.Title, item.WatchedAt, item.SuggestionState));
        var failed = (await H.Repository.GetAsync(V021Seed.Failed, default))!;
        Assert.Equal((ItemStatus.Failed, FailureCode.NotYetAvailable, "Not yet.", true), (failed.Status, failed.FailureCode, failed.FailureMessage, failed.Retryable));

        var gist = (await H.Repository.GetGistAsync(V021Seed.Full, default))!;
        Assert.Equal([new Addition(100, "A demonstration", AdditionKind.Substance)], gist.Additions);
        Assert.Equal([new TimeRange(500, 600)], gist.UncoveredRanges);
        Assert.Equal([(100, "Quote 1"), (200, "Quote 2"), (300, "Quote 3")], gist.KeyPoints.Select(k => (k.StartSeconds, k.Quote!)));
        Assert.Equal(["first line", "second line"], (await H.Repository.GetTranscriptAsync(V021Seed.Full, default))!.Segments.Select(s => s.Text));
    }

    [Fact]
    public async Task SC009_The_suggestion_the_ratings_the_description_and_the_check_are_read()
    {
        var suggestion = (await H.Taste.GetSuggestionAsync(V021Seed.Full, default))!;
        Assert.Equal((Verdict.Skim, "One part shows more.", true), (suggestion.Verdict, suggestion.Reason, suggestion.WithAdditions));
        Assert.Equal([new JumpMark(JumpTarget.Addition, 1)], suggestion.JumpTo);
        Assert.Equal([V021Seed.KeptRating], suggestion.RatingIds);

        var ratings = await H.Taste.ListRatedAsync(null, default);
        Assert.Equal([V021Seed.Rating, V021Seed.KeptRating], ratings.Select(r => r.Rating.Id).Order(StringComparer.Ordinal));
        Assert.Equal("my words", ratings.Single(r => r.Rating.Id == V021Seed.Rating).Rating.Words);
        Assert.Equal(V021Seed.KeptSuggestion, ratings.Single(r => r.Rating.Id == V021Seed.KeptRating).Answered!.Id);
        Assert.Equal(V021Seed.Description, (await H.Taste.GetDescriptionAsync(default))!.Text);

        var check = Assert.Single(await H.Checks.ListAsync(default));
        Assert.Equal((V021Seed.Check, TasteCheckState.Finished, 2000, 100), (check.Id, check.State, check.InputTokens, check.OutputTokens));
        var result = Assert.Single(await H.Checks.GetResultsAsync(V021Seed.Check, default));
        Assert.Equal((Verdict.Watch, Verdict.Skip, Verdict.Watch, true), (result.OwnersVerdict, result.DefaultVerdict, result.CurrentVerdict, result.Watched));
    }
}

[Trait("Category", "Persistence")]
public class SqliteUpgradeFromV021Tests : UpgradeFromV021Tests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal", SeedAsync);
}

[Trait("Category", "Persistence")]
public class PostgresUpgradeFromV021Tests : UpgradeFromV021Tests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!, SeedAsync);
    }
}
