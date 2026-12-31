using System.Diagnostics;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;
using Winnow.Core.Tags;
using Winnow.Infrastructure.Persistence;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>
/// SC-002 on the server: in a library of 2,000 gists, 19 of 20 searches take at most half of the second that the owner may wait. The other
/// half is for the way to the browser and for drawing.
/// </summary>
public abstract class SearchSpeedTests : IAsyncLifetime
{
    private static readonly TimeSpan Allowed = TimeSpan.FromMilliseconds(500);

    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => H = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    [Fact]
    public async Task Searches_are_fast_enough_also_right_after_a_change()
    {
        var library = InventedLibrary.Make(InventedLibrary.Large);
        var ids = await InventedLibrary.StoreAsync(H.Factory, library);
        var search = new LibrarySearch(new SearchSource(H.Factory));
        Assert.Equal(InventedLibrary.Large, await search.PrepareAsync(default));

        var paragraph = string.Join(' ', library[1500].KeyPoints!.Select(k => k.Text)).PadRight(TypedWords.MaxLength)[..TypedWords.MaxLength];
        string[] typed = ["s", "bread", "bbc", "b b c", "creme brulee", "smørrebrød in winter craft", "料理", "nothing like this", "glaicer meazure temprature", library[42].Title, paragraph];
        Filter[] filters =
        [
            .. typed.Select(words => new Filter(TypedWords.Read(words))),
            new([]) { Verdicts = [Verdict.Watch, Verdict.Skip] },
            new([]) { TagKeys = [TagRules.KeyOf("food")] },
            new([]) { Untagged = true },
            new(TypedWords.Read("tempreature")) { Verdicts = [Verdict.Skim], TagKeys = [TagRules.KeyOf("craft")] },
        ];
        List<(TimeSpan Time, string What)> times = [];
        for (var round = 0; round < 4; round++)
        {
            foreach (var filter in filters)
            {
                if (round % 2 == 1)
                {
                    await ChangeAsync(ids[times.Count / 2]);
                }

                // The page asks for the gists, with why each was found, and at the same time for their tags, while these are open.
                var watch = Stopwatch.StartNew();
                var found = await search.FindAsync(filter, default);
                var items = await H.Repository.GetAsync([.. found.Exact.Concat(found.Similar).Take(50)], default);
                var why = await search.ExplainAsync(items.ToDictionary(i => i.Id, i => i.Status == ItemStatus.Done), filter.Words, default);
                times.Add((watch.Elapsed, $"{filter.Words.Count} words, {found.Exact.Count} and {found.Similar.Count} gists with {why.Count} lines"));
                watch.Restart();
                var tags = await search.OfferTagsAsync(filter, [], withSimilar: true, default);
                times.Add((watch.Elapsed, $"{filter.Words.Count} words, {tags.Tags.Count} tags"));
            }
        }

        Assert.Contains(times, t => t.What.Contains(", 0 and ", StringComparison.Ordinal) && !t.What.Contains(" and 0 ", StringComparison.Ordinal)); // some only have similar ones
        var slow = times.Where(t => t.Time > Allowed).ToList();
        Assert.True(slow.Count <= times.Count / 20, $"{slow.Count} of {times.Count} were too slow: {string.Join(", ", slow.Select(s => $"{s.Time.TotalMilliseconds:F0} ms for {s.What}"))}");
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join(", ", times.OrderByDescending(t => t.Time).Take(8).Select(t => $"{t.Time.TotalMilliseconds:F0} ms for {t.What}")));
    }

    private async Task ChangeAsync(string id)
    {
        H.Clock.Advance(TimeSpan.FromSeconds(1));
        var item = (await H.Repository.GetAsync(id, default))!;
        if (item.Status == ItemStatus.Done)
        {
            item.RequestSuggestion(H.Clock.GetUtcNow());
        }
        else
        {
            item.Retry(H.Clock.GetUtcNow());
        }

        await H.Repository.UpdateAsync(item, default);
    }
}

[Trait("Category", "Persistence")]
public class SqliteSearchSpeedTests : SearchSpeedTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public class PostgresSearchSpeedTests : SearchSpeedTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
