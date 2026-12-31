using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;
using Winnow.Core.Taste;
using Winnow.Infrastructure.Persistence;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>
/// What the search reads from a database, on every provider: each way to change a gist is seen by the next search
/// (specs/009-library-search/research.md, R2), and what is deleted is never read.
/// </summary>
public abstract class SearchPersistenceTests : IAsyncLifetime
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

    private DateTimeOffset Now => H.Clock.GetUtcNow();

    private async Task<IReadOnlyList<string>> FindAsync(string words) => (await _search.FindAsync(new Filter(TypedWords.Read(words)), default)).Exact;

    private Task<IReadOnlyList<string>> StoreAsync(params InventedGist[] gists) => InventedLibrary.StoreAsync(H.Factory, gists);

    private Gist NewGist(string id, string tldr, IReadOnlyList<Addition>? additions = null)
    {
        var gist = Gist.Create(id, "en", tldr, "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], additions, "p", "m", Now, 600);
        gist.SetTags(["pottery"]);
        return gist;
    }

    [Fact]
    public async Task Everything_that_is_searched_is_read()
    {
        var ids = await StoreAsync(
            new InventedGist("Intitle", "Inchannel", "Insummary", [new("Inpoint", 0, "Inquote"), new("b", 1, null), new("c", 2, null)],
                [new Addition(1, "Inwatching", AdditionKind.Substance), new Addition(2, "Infiller", AdditionKind.Filler)], ["intag", "other tag"]),
            new InventedGist("Failed", "Inchannel", Done: false));

        foreach (var word in new[] { "intitle", "insummary", "inpoint", "inquote", "inwatching", "intag", "other-tag" })
        {
            Assert.Equal([ids[0]], await FindAsync(word));
        }

        Assert.Equal([ids[1], ids[0]], await FindAsync("inchannel"));
        Assert.Equal([ids[1]], await FindAsync("failed"));
        Assert.Empty(await FindAsync("infiller"));
        Assert.Empty(await FindAsync("anyone")); // for whom it is, and by which model, is not searched
        Assert.Empty(await FindAsync("seed"));
    }

    [Fact]
    public async Task A_new_item_is_found_by_its_title_as_soon_as_that_is_known_and_by_its_gist_when_it_is_done()
    {
        await StoreAsync(new InventedGist("Glaciers"));
        Assert.Empty(await FindAsync("tides"));

        var item = Item.Create(H.Ids.NewId(), YouTubeVideoId.FromValue(H.NextVideoId()), "https://youtu.be/x", Now);
        await H.Repository.AddAsync(item, default);
        Assert.Equal(2, (await FindAsync(string.Empty)).Count);

        H.Clock.Advance(TimeSpan.FromSeconds(1));
        item.Claim("w", Now.AddMinutes(5), Now);
        item.SetVideoDetails(new VideoDetails("Tides", "By the sea", null, 600, null, null), Now);
        item.BeginSummarising(Now);
        await H.Repository.UpdateAsync(item, default);
        Assert.Equal([item.Id], await FindAsync("tides sea"));

        await H.Repository.SaveGistAsync(NewGist(item.Id, "About the moon."), default);
        Assert.Empty(await FindAsync("moon"));

        H.Clock.Advance(TimeSpan.FromSeconds(1));
        item.Complete(Now, hasSuggestion: false);
        await H.Repository.UpdateAsync(item, default);
        Assert.Equal([item.Id], await FindAsync("moon pottery"));
    }

    [Fact]
    public async Task A_gist_that_is_made_again_is_found_by_its_new_text_and_not_by_the_old_one()
    {
        var id = (await StoreAsync(new InventedGist("Clay", Tldr: "Before.", Tags: ["ceramics"])))[0];
        Assert.Equal([id], await FindAsync("before ceramics"));

        H.Clock.Advance(TimeSpan.FromSeconds(1));
        var item = (await H.Repository.GetAsync(id, default))!;
        item.RequestReprocessing(Now);
        Assert.True(await H.Repository.RequestReprocessingAsync(item, default));
        Assert.Equal([id], await FindAsync("before"));

        var claimed = (await H.Queue.ClaimNextReprocessingAsync("w", TimeSpan.FromMinutes(5), default))!;
        H.Clock.Advance(TimeSpan.FromSeconds(1));
        claimed.FinishReprocessing(Now);
        var suggestion = Suggestion.Create(H.Ids.NewId(), id, new VerdictDraft(Verdict.Watch, "Good.", false, [], "p", "m"), new string('a', 64), [], Now);
        Assert.True(await H.Repository.ReplaceGistAsync(claimed, "w", NewGist(id, "After."), suggestion, default));

        Assert.Equal([id], await FindAsync("after pottery"));
        Assert.Empty(await FindAsync("before"));
        Assert.Empty(await FindAsync("ceramics"));
    }

    [Fact]
    public async Task What_watching_adds_is_found_when_an_old_gist_gets_it_later()
    {
        var id = (await StoreAsync(new InventedGist("Clay")))[0];
        Assert.Empty(await FindAsync("demonstration"));

        var gist = (await H.Repository.GetGistAsync(id, default))!;
        gist.AddAdditions([new Addition(1, "A demonstration", AdditionKind.Substance)]);
        await H.Repository.SaveAdditionsAsync(gist, default);

        Assert.Equal([id], await FindAsync("demonstration"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_deleted_gist_is_neither_found_nor_read_also_when_its_rating_is_kept(bool keepRating)
    {
        var ids = await StoreAsync(new InventedGist("Clay", OwnersVerdict: "skip"), new InventedGist("Clay again"));
        Assert.Equal(2, (await FindAsync("clay")).Count);

        if (keepRating)
        {
            Assert.True(await H.Taste.RemoveKeepingRatingAsync(ids[0], Now, default));
        }
        else
        {
            Assert.True(await H.Repository.DeleteAsync(ids[0], default));
        }

        Assert.Equal([ids[1]], await FindAsync("clay"));
        Assert.Empty(await new SearchSource(H.Factory).ReadAsync([ids[0]], default));
        Assert.Equal([ids[1]], (await new SearchSource(H.Factory).GetStatesAsync(default)).Select(s => s.Id));
    }

    [Fact]
    public async Task The_whole_library_is_read_in_pieces_and_the_order_inside_a_gist_is_kept()
    {
        const int Count = 1100; // more than two pieces
        var library = InventedLibrary.Make(Count);
        var ids = await InventedLibrary.StoreAsync(H.Factory, library);

        var read = (await new SearchSource(H.Factory).ReadAsync(ids, default)).ToDictionary(t => t.Id);

        Assert.Equal(Count, read.Count);
        for (var i = 0; i < Count; i++)
        {
            var (expected, actual) = (library[i], read[ids[i]]);
            Assert.Equal((expected.Title, expected.Channel, expected.Done), (actual.Title, actual.ChannelName, actual.Gist is not null));
            if (expected.Done)
            {
                Assert.Equal(expected.KeyPoints!.Select(k => (k.Text, k.Quote)), actual.Gist!.KeyPoints.Select(k => (k.Text, k.Quote)));
                Assert.Equal(expected.Tags!, actual.Gist.Tags.Select(t => t.Name));
                Assert.Equal(expected.Additions, actual.Gist.Additions);
            }
        }
    }

    /// <summary>
    /// FR-023. The answers are compared with fixed ones that need no database, so what holds for one provider here holds for both.
    /// </summary>
    [Fact]
    public async Task Every_database_gives_the_answers_that_the_library_itself_gives()
    {
        var library = InventedLibrary.Make(300);
        var ids = await InventedLibrary.StoreAsync(H.Factory, library);
        var states = ids.Select((id, i) => new ItemState(id, library[i].Done ? ItemStatus.Done : ItemStatus.Failed, Now, false)).ToList();
        var inMemory = LibraryIndex.Empty.With(states, ids.Select((id, i) => TextsOf(id, library[i])).ToDictionary(t => t.Id));

        foreach (var words in new[] { "sourdough", "creme brulee", "bbc", "b.b.c. winter", "wi-fi", "c#", "zürich facade", "料理", "part 1", "umbrellas", "smorrebrod sea craft", "nothing like this" })
        {
            var expected = inMemory.Find(new Filter(TypedWords.Read(words))).Exact;
            Assert.Equal(expected, await FindAsync(words));
            Assert.Equal(words is "umbrellas" or "nothing like this", expected.Count == 0);
        }
    }

    private static ItemTexts TextsOf(string id, InventedGist gist) => new(id, gist.Title, gist.Channel, gist.Done
        ? new GistTexts(
            gist.Tldr, [.. gist.KeyPoints!.Select(k => new KeyPointTexts(k.Text, k.Quote))], gist.Additions,
            [.. gist.Tags!.Select(t => new TagText(t, Core.Tags.TagRules.KeyOf(t)))])
        : null);
}

[Trait("Category", "Persistence")]
public class SqliteSearchPersistenceTests : SearchPersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public class PostgresSearchPersistenceTests : SearchPersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
