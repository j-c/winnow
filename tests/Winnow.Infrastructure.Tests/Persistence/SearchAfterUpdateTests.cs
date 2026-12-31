using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;
using Winnow.Infrastructure.Persistence;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>
/// 009 SC-007: after an update, each gist that is there already can be found, whichever version made it, and nothing is made again for it.
/// </summary>
public abstract class SearchAfterUpdateTests
{
    protected abstract Task<PersistenceHarness> CreateHarnessAsync(Func<IDbContextFactory<WinnowDbContext>, Task>? before);

    [Theory]
    [InlineData("v0.1.0", 3)]
    [InlineData("v0.2.1", 1)]
    [InlineData("v0.8.0", InventedLibrary.SeveralPages - 5)] // stores the same as this version; five of these failed
    public async Task SC007_Each_gist_is_found_by_its_title_and_by_its_summary_and_none_is_made_again(string version, int gists)
    {
        await using var h = await CreateHarnessAsync(version switch
        {
            "v0.1.0" => V010Seed.CreateAsync,
            "v0.2.1" => V021Seed.CreateAsync,
            _ => null,
        });
        if (version == "v0.8.0")
        {
            await InventedLibrary.StoreAsync(h.Factory, InventedLibrary.Make(InventedLibrary.SeveralPages), cancellationToken: TestContext.Current.CancellationToken);
        }

        var before = await ReadAsync(h);
        var search = new LibrarySearch(new SearchSource(h.Factory));
        var done = before.Items.Where(i => i is { Status: ItemStatus.Done, RemovedAt: null }).ToList();
        Assert.Equal(gists, done.Count);
        foreach (var item in done)
        {
            Assert.Contains(item.Id, await FindAsync(search, item.Title!));
            Assert.Contains(item.Id, await FindAsync(search, before.Gists.Single(g => g.ItemId == item.Id).Tldr));
        }

        var after = await ReadAsync(h);
        Assert.Equal(before.Items.Select(i => (i.Id, i.Status, i.UpdatedAt)), after.Items.Select(i => (i.Id, i.Status, i.UpdatedAt)));
        Assert.Equal(before.Gists.Select(g => (g.ItemId, g.CreatedAt)), after.Gists.Select(g => (g.ItemId, g.CreatedAt)));
        Assert.Equal(before.Calls, after.Calls);
    }

    private static async Task<IReadOnlyList<string>> FindAsync(LibrarySearch search, string words) =>
        (await search.FindAsync(new Filter(TypedWords.Read(words)), TestContext.Current.CancellationToken)).Exact;

    private static async Task<(List<Item> Items, List<Gist> Gists, int Calls)> ReadAsync(PersistenceHarness h)
    {
        await using var db = await h.Factory.CreateDbContextAsync(TestContext.Current.CancellationToken);
        return (
            await db.Items.AsNoTracking().OrderBy(i => i.Id).ToListAsync(TestContext.Current.CancellationToken),
            await db.Gists.AsNoTracking().OrderBy(g => g.ItemId).ToListAsync(TestContext.Current.CancellationToken),
            await db.LlmCalls.CountAsync(TestContext.Current.CancellationToken));
    }
}

[Trait("Category", "Persistence")]
public class SqliteSearchAfterUpdateTests : SearchAfterUpdateTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync(Func<IDbContextFactory<WinnowDbContext>, Task>? before) =>
        PersistenceHarness.CreateSqliteAsync("wal", before);
}

[Trait("Category", "Persistence")]
public class PostgresSearchAfterUpdateTests : SearchAfterUpdateTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync(Func<IDbContextFactory<WinnowDbContext>, Task>? before)
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!, before);
    }
}
