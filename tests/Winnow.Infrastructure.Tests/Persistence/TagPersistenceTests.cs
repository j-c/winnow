using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Tags;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>Tags in the database (specs/005-gist-tags/data-model.md), on every provider.</summary>
public abstract class TagPersistenceTests : IAsyncLifetime
{
    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => H = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    private DateTimeOffset Now => H.Clock.GetUtcNow();

    private async Task<Gist> GistAsync(params string[] tags)
    {
        H.Clock.Advance(TimeSpan.FromMilliseconds(5));
        var video = H.NextVideoId();
        var item = Item.Create(H.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", Now);
        await H.Repository.AddAsync(item, default);
        var gist = Gist.Create(item.Id, "en", "tldr", "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], [], "p", "m", Now, 600);
        gist.SetTags(tags);
        await H.Repository.SaveGistAsync(gist, default);
        return gist;
    }

    private async Task<IEnumerable<(int, string, string)>> StoredAsync(string itemId) =>
        (await H.Repository.GetGistAsync(itemId, default))!.Tags.Select(t => (t.Ordinal, t.Name, t.Key));

    [Fact]
    public async Task Tags_are_read_with_their_gist_in_their_order()
    {
        var gist = await GistAsync("rye bread", "baking", "a", "caf\u00e9 culture");

        Assert.Equal([(1, "rye bread", "ryebread"), (2, "baking", "baking"), (3, "a", "a"), (4, "caf\u00e9 culture", "caf\u00e9culture")], await StoredAsync(gist.ItemId));
        Assert.Equal(3, (await H.Repository.GetGistAsync(gist.ItemId, default))!.KeyPoints.Count);
        Assert.Empty(await StoredAsync((await GistAsync()).ItemId));
    }

    [Fact]
    public async Task Storing_tags_again_replaces_them_and_touches_no_other_gist()
    {
        var gist = await GistAsync("rye bread", "baking");
        var other = await GistAsync("baking", "bread");

        gist.SetTags(["baking", "sourdough", "bread"]);
        await H.Repository.SaveTagsAsync(gist, default);

        Assert.Equal([(1, "baking", "baking"), (2, "sourdough", "sourdough"), (3, "bread", "bread")], await StoredAsync(gist.ItemId));
        Assert.Equal([(1, "baking", "baking"), (2, "bread", "bread")], await StoredAsync(other.ItemId));
        Assert.Equal("tldr", (await H.Repository.GetGistAsync(gist.ItemId, default))!.Tldr);
    }

    [Fact]
    public async Task The_same_key_twice_on_one_gist_is_refused_by_the_database_too()
    {
        var gist = await GistAsync("rye bread", "baking");

        await using var db = await H.Factory.CreateDbContextAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlAsync(
            $"INSERT INTO \"GistTags\" (\"GistItemId\", \"Ordinal\", \"Name\", \"Key\") VALUES ({gist.ItemId}, 3, 'rye-bread', 'ryebread')"));
        Assert.Equal(2, await db.GistTags.CountAsync());
    }

    [Fact]
    public async Task Tags_for_a_gist_that_is_gone_are_not_stored()
    {
        var gist = await GistAsync("baking");
        await H.Repository.DeleteAsync(gist.ItemId, default);

        await Assert.ThrowsAsync<DbUpdateException>(() => H.Repository.SaveTagsAsync(gist, default));

        await using var db = await H.Factory.CreateDbContextAsync();
        Assert.Empty(await db.GistTags.ToListAsync());
    }

    [Fact]
    public async Task Deleting_an_item_deletes_its_tags_and_no_others()
    {
        var gist = await GistAsync("rye bread", "baking");
        var other = await GistAsync("baking");

        await H.Repository.DeleteAsync(gist.ItemId, default);

        await using var db = await H.Factory.CreateDbContextAsync();
        Assert.Equal([other.ItemId], await db.GistTags.Select(t => t.GistItemId).ToListAsync());
    }

    [Fact]
    public async Task The_library_has_the_tags_of_all_other_gists_each_with_how_many_have_it()
    {
        var gist = await GistAsync("rye bread", "only here");
        await GistAsync("home baking", "rye bread");
        await GistAsync("home-baking", "wheat");
        var gone = await GistAsync("home baking", "forgotten");
        var last = await GistAsync("home-baking");
        await GistAsync("home-baking");
        await H.Repository.DeleteAsync(gone.ItemId, default);

        var library = await H.Repository.GetLibraryTagsAsync(gist.ItemId, default);

        Assert.Equal(["home-baking", "rye bread", "wheat"], library.For(gist, null)); // three gists write it with a hyphen, and one without
        Assert.Equal(["home-baking"], library.Spell(["homebaking"]));
        Assert.Contains("only here", (await H.Repository.GetLibraryTagsAsync(last.ItemId, default)).For(gist, null));
        Assert.Empty((await H.Repository.GetLibraryTagsAsync((await OnlyOneAsync()).ItemId, default)).For(gist, null));

        async Task<Gist> OnlyOneAsync()
        {
            await using (var db = await H.Factory.CreateDbContextAsync())
            {
                await db.Items.ExecuteDeleteAsync();
            }

            return await GistAsync("rye bread");
        }
    }

    [Fact]
    public async Task All_gists_with_a_tag_are_found_by_its_key_whatever_its_spelling()
    {
        var one = await GistAsync("home baking", "bread");
        await GistAsync("bread");
        var three = await GistAsync("home-baking");
        await using var db = await H.Factory.CreateDbContextAsync();

        var found = await db.GistTags.Where(t => t.Key == TagRules.KeyOf("Home Baking")).Select(t => t.GistItemId).Order().ToListAsync();

        Assert.Equal([one.ItemId, three.ItemId], found);
    }

    [Fact]
    public async Task An_older_copy_of_an_item_leaves_its_reprocessing_as_it_is()
    {
        var gist = await GistAsync();
        var older = (await H.Repository.GetAsync(gist.ItemId, default))!;
        var after = Now.AddMinutes(1);
        await using (var db = await H.Factory.CreateDbContextAsync())
        {
            await db.Items.Where(i => i.Id == gist.ItemId).ExecuteUpdateAsync(set => set
                .SetProperty(i => i.ReprocessState, ReprocessState.Failed)
                .SetProperty(i => i.ReprocessFailure, FailureCode.ProviderUnavailable)
                .SetProperty(i => i.ReprocessAttempts, 2)
                .SetProperty(i => i.ReprocessAfter, after));
        }

        older.Claim("w", Now.AddMinutes(5), Now);
        await H.Repository.UpdateAsync(older, default);

        var stored = (await H.Repository.GetAsync(gist.ItemId, default))!;
        Assert.Equal((ItemStatus.FetchingCaptions, "w"), (stored.Status, stored.LeaseOwner));
        Assert.Equal((ReprocessState.Failed, FailureCode.ProviderUnavailable, 2, after), (stored.ReprocessState, stored.ReprocessFailure, stored.ReprocessAttempts, stored.ReprocessAfter));
    }
}

[Trait("Category", "Persistence")]
public class SqliteTagPersistenceTests : TagPersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public class PostgresTagPersistenceTests : TagPersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
