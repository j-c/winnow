using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Search;
using Winnow.Core.Taste;
using Winnow.Infrastructure.Persistence;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>009 FR-009: the verdict that is searched for is the one that the row of a gist shows, the owner's or else Winnow's.</summary>
public abstract class SearchVerdictTests : IAsyncLifetime
{
    private LibrarySearch _search = null!;

    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync()
    {
        H = await CreateHarnessAsync();
        _search = new LibrarySearch(new SearchSource(H.Factory));
    }

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    private async Task<IReadOnlyList<string>> FindAsync(params Verdict[] verdicts) =>
        (await _search.FindAsync(new Filter([]) { Verdicts = verdicts }, TestContext.Current.CancellationToken)).Exact;

    private async Task SuggestAsync(string id, Verdict verdict)
    {
        H.Clock.Advance(TimeSpan.FromSeconds(1));
        var taste = TasteText.Create(TasteText.Default, isOwners: false, H.Clock.GetUtcNow());
        JumpMark[] marks = verdict == Verdict.Skim ? [new JumpMark(JumpTarget.KeyPoint, 1)] : [];
        await H.Taste.AddSuggestionAsync(
            Suggestion.Create(H.Ids.NewId(), id, new VerdictDraft(verdict, "Because.", false, marks, "p", "m"), taste.Hash, [], H.Clock.GetUtcNow()), taste, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FR009_Each_verdict_finds_the_gists_whose_row_shows_it()
    {
        var ids = await InventedLibrary.StoreAsync(
            H.Factory,
            [
                new("Only suggested", Verdict: "watch"),
                new("Corrected", Verdict: "skip", OwnersVerdict: "watch"),
                new("Rated without a suggestion", OwnersVerdict: "skim"),
                new("Neither"),
                new("Suggested again", Verdict: "watch"),
                new("Its suggestion was for an earlier gist", Verdict: "watch"),
                new("Not done", Done: false),
            ],
            cancellationToken: TestContext.Current.CancellationToken);
        await SuggestAsync(ids[4], Verdict.Skim);
        await SuggestAsync(ids[4], Verdict.Skip);
        await SuggestAsync(ids[6], Verdict.Skip); // its row shows no verdict
        await using (var db = await H.Factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            await db.Suggestions.Where(s => s.ItemId == ids[5]).ExecuteUpdateAsync(set => set.SetProperty(s => s.OfEarlierGist, true), TestContext.Current.CancellationToken);
        }

        Assert.Equal([ids[1], ids[0]], await FindAsync(Verdict.Watch));
        Assert.Equal([ids[2]], await FindAsync(Verdict.Skim));
        Assert.Equal([ids[4]], await FindAsync(Verdict.Skip));
        Assert.Equal([ids[4], ids[1], ids[0]], await FindAsync(Verdict.Skip, Verdict.Watch));
        Assert.Equal([ids[4], ids[2], ids[1], ids[0]], await FindAsync(Verdict.Skip, Verdict.Watch, Verdict.Skim));
        Assert.Equal(ids.Reverse(), await FindAsync());
    }

    [Fact]
    public async Task A_rating_counts_for_the_very_next_search_although_no_text_has_changed()
    {
        var id = (await InventedLibrary.StoreAsync(H.Factory, [new("Clay", Verdict: "skip")], cancellationToken: TestContext.Current.CancellationToken))[0];
        Assert.Equal([id], await FindAsync(Verdict.Skip));

        var rating = Rating.Create(H.Ids.NewId(), id, Verdict.Watch, null, H.Clock.GetUtcNow());
        await H.Taste.SaveRatingAsync(rating, isNew: true, TestContext.Current.CancellationToken);
        Assert.Empty(await FindAsync(Verdict.Skip));
        Assert.Equal([id], await FindAsync(Verdict.Watch));

        Assert.True(await H.Taste.ForgetRatingAsync(rating.Id, TestContext.Current.CancellationToken));
        Assert.Equal([id], await FindAsync(Verdict.Skip));
    }
}

[Trait("Category", "Persistence")]
public class SqliteSearchVerdictTests : SearchVerdictTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public class PostgresSearchVerdictTests : SearchVerdictTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
