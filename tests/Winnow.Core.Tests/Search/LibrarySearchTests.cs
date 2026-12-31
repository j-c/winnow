using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;
using static Winnow.Core.Tests.Search.SearchTestData;

namespace Winnow.Core.Tests.Search;

/// <summary>How the index stays right (data-model.md, "Rules of the index").</summary>
public class LibrarySearchTests
{
    private readonly Source _source = new();
    private readonly LibrarySearch _search;

    public LibrarySearchTests() => _search = new LibrarySearch(_source);

    private async Task<string> FindAsync(string words) => string.Join(' ', (await _search.FindAsync(new Filter(TypedWords.Read(words)), default)).Exact);

    [Fact]
    public async Task Each_search_sees_what_is_new_and_reads_only_that()
    {
        _source.Put("1", "Rye bread");
        _source.Put("2", "Glaciers");
        Assert.Equal("1", await FindAsync("bread"));
        Assert.Equal(["1 2"], _source.TakeRead());

        Assert.Equal("2", await FindAsync("glaciers"));
        Assert.Empty(_source.TakeRead());

        _source.Put("3", "More bread");
        Assert.Equal("3 1", await FindAsync("bread"));
        Assert.Equal(["3"], _source.TakeRead());

        _source.Remove("1");
        Assert.Equal("3", await FindAsync("bread"));
        Assert.Empty(_source.TakeRead());
    }

    [Theory]
    [InlineData("time")]
    [InlineData("status")]
    [InlineData("additions")]
    public async Task Each_part_of_the_state_makes_an_item_be_read_again(string part)
    {
        _source.Put("1", "Rye bread", State("1", additions: false));
        _source.Put("2", "Glaciers");
        await FindAsync("bread");
        _source.TakeRead();

        _source.Put("1", "Tides", part switch
        {
            "time" => State("1", minute: 1, additions: false),
            "status" => State("1", ItemStatus.Failed, additions: false),
            _ => State("1", additions: true),
        });

        Assert.Equal("1", await FindAsync("tides"));
        Assert.Equal(["1"], _source.TakeRead());
    }

    [Fact]
    public async Task Searches_at_the_same_time_build_the_index_once()
    {
        _source.Put("1", "Rye bread");
        var go = _source.Hold();

        var searches = Enumerable.Range(0, 5).Select(_ => FindAsync("bread")).ToList();
        go.SetResult();

        Assert.All(await Task.WhenAll(searches), found => Assert.Equal("1", found));
        Assert.Equal(["1"], _source.TakeRead());
    }

    [Fact]
    public async Task Whoever_stops_waiting_does_not_stop_the_reading_for_the_others()
    {
        _source.Put("1", "Rye bread");
        var go = _source.Hold();
        using var impatient = new CancellationTokenSource();
        var first = _search.FindAsync(new Filter(TypedWords.Read("rye")), impatient.Token);
        var second = _search.FindAsync(new Filter(TypedWords.Read("rye")), impatient.Token);
        var third = FindAsync("bread");

        await impatient.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        go.SetResult();

        Assert.Equal("1", await third);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.Equal(["1"], _source.TakeRead());
    }

    [Fact]
    public async Task A_change_while_the_texts_are_read_is_seen_by_the_next_search()
    {
        _source.Put("1", "Rye bread");
        var go = _source.Hold();
        var first = FindAsync("tides");
        _source.Put("1", "Tides", State("1", minute: 1)); // after its state was read, before its text
        go.SetResult();
        await first;
        _source.TakeRead();

        Assert.Equal("1", await FindAsync("tides"));
        Assert.Equal(["1"], _source.TakeRead());
    }

    [Fact]
    public async Task A_reading_that_fails_is_tried_again_by_the_next_search()
    {
        _source.Put("1", "Rye bread");
        _source.Fails = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => FindAsync("bread"));

        _source.Fails = false;
        Assert.Equal("1", await FindAsync("bread"));
    }

    [Fact]
    public async Task Verdicts_are_asked_for_at_each_search_that_needs_them_and_at_no_other()
    {
        _source.Put("1", "Rye bread");
        _source.Put("2", "More bread");
        _source.Put("3", "Bread that failed", State("3", ItemStatus.Failed));
        _source.Verdicts["1"] = Verdict.Watch;
        _source.Verdicts["3"] = Verdict.Watch; // left over, and its row does not show it
        async Task<string> WatchAsync() => string.Join(' ', (await _search.FindAsync(new Filter(TypedWords.Read("bread")) { Verdicts = [Verdict.Watch] }, default)).Exact);

        Assert.Equal("3 2 1", await FindAsync("bread"));
        Assert.Equal(0, _source.TimesAskedForVerdicts);
        Assert.Equal("1", await WatchAsync());

        _source.Verdicts["2"] = Verdict.Watch; // the state of the item is the same as before
        Assert.Equal("2 1", await WatchAsync());
        Assert.Equal(2, _source.TimesAskedForVerdicts);
    }

    [Fact]
    public async Task Preparing_reads_everything_and_says_how_much()
    {
        _source.Put("1", "Rye bread");
        _source.Put("2", "Glaciers");

        Assert.Equal(2, await _search.PrepareAsync(default));
        Assert.Equal(["1 2"], _source.TakeRead());
        Assert.Equal("1", await FindAsync("bread"));
        Assert.Empty(_source.TakeRead());
    }

    /// <summary>A library in memory that remembers what was read from it.</summary>
    private sealed class Source : ISearchSource
    {
        private readonly SortedDictionary<string, (ItemState State, ItemTexts Texts)> _items = [];
        private readonly List<string> _read = [];
        private Task _held = Task.CompletedTask;

        public bool Fails { get; set; }

        public Dictionary<string, Verdict> Verdicts { get; } = [];

        public int TimesAskedForVerdicts { get; private set; }

        public void Put(string id, string title, ItemState? state = null) => _items[id] = (state ?? State(id), Texts(id, title));

        public void Remove(string id) => _items.Remove(id);

        /// <summary>The next readings of texts wait for this.</summary>
        public TaskCompletionSource Hold()
        {
            var go = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _held = go.Task;
            return go;
        }

        public string[] TakeRead()
        {
            string[] read = [.. _read];
            _read.Clear();
            return read;
        }

        public Task<IReadOnlyList<ItemState>> GetStatesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ItemState>>([.. _items.Values.Select(i => i.State)]);

        public Task<IReadOnlyDictionary<string, Verdict>> GetVerdictsAsync(CancellationToken cancellationToken)
        {
            TimesAskedForVerdicts++;
            return Task.FromResult<IReadOnlyDictionary<string, Verdict>>(Verdicts);
        }

        public async Task<IReadOnlyList<ItemTexts>> ReadAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
        {
            await _held.WaitAsync(cancellationToken);
            if (Fails)
            {
                throw new InvalidOperationException("The database is away.");
            }

            _read.Add(string.Join(' ', ids));
            return [.. ids.Where(_items.ContainsKey).Select(id => _items[id].Texts)];
        }
    }
}
