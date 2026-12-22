using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;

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
