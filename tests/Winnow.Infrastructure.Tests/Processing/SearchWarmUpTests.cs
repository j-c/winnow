using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;
using Winnow.Infrastructure.Processing;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Processing;

/// <summary>The library is read for the search while Winnow starts, and nobody waits for it who does not search.</summary>
public class SearchWarmUpTests
{
    private readonly SlowSource _source = new();
    private readonly LibrarySearch _search;
    private readonly CapturedLogs _logs = new();
    private readonly SearchWarmUp _warmUp;

    public SearchWarmUpTests()
    {
        _search = new LibrarySearch(_source);
        _warmUp = new SearchWarmUp(_search, new LoggerFactory([_logs]).CreateLogger<SearchWarmUp>());
    }

    [Fact]
    public async Task The_start_does_not_wait_for_it_and_a_search_in_that_time_gets_the_right_answer()
    {
        await _warmUp.StartAsync(default).WaitAsync(TimeSpan.FromSeconds(10)); // would hang if it read first
        var early = Task.Run(() => _search.FindAsync(new Filter(TypedWords.Read("bread")), default));
        Assert.False(early.IsCompleted);

        _source.Go.Set();

        Assert.Equal(["1"], (await early.WaitAsync(TimeSpan.FromSeconds(10))).Exact);
        await _warmUp.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(1, _source.Readings);
        Assert.Contains("knows 1 item", _logs.All);
        Assert.DoesNotContain("bread", _logs.All, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_failure_is_only_logged_without_any_text_and_the_next_search_tries_again()
    {
        _source.Fails = true;
        _source.Go.Set();
        await _warmUp.StartAsync(default);
        await _warmUp.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Contains("could not be read for the search (InvalidOperationException)", _logs.All);
        Assert.DoesNotContain("bread", _logs.All, StringComparison.OrdinalIgnoreCase);

        _source.Fails = false;
        Assert.Equal(["1"], (await _search.FindAsync(new Filter(TypedWords.Read("bread")), default)).Exact);
    }

    [Fact]
    public async Task Stopping_while_it_waits_is_no_failure()
    {
        var reading = Task.Run(() => _search.PrepareAsync(default)); // somebody else is first
        Assert.True(_source.Started.Wait(TimeSpan.FromSeconds(10)));
        await _warmUp.StartAsync(default);

        await _warmUp.StopAsync(default).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.DoesNotContain("could not be read", _logs.All);

        _source.Go.Set();
        await reading;
    }

    /// <summary>Holds the thread while it reads, as SQLite does.</summary>
    private sealed class SlowSource : ISearchSource
    {
        public ManualResetEventSlim Go { get; } = new();

        public ManualResetEventSlim Started { get; } = new();

        public bool Fails { get; set; }

        public int Readings { get; private set; }

        public Task<IReadOnlyList<ItemState>> GetStatesAsync(CancellationToken cancellationToken)
        {
            Started.Set();
            Go.Wait(TimeSpan.FromSeconds(30), cancellationToken);
            return Fails
                ? throw new InvalidOperationException("Something about Rye bread.")
                : Task.FromResult<IReadOnlyList<ItemState>>([new ItemState("1", ItemStatus.Done, DateTimeOffset.UnixEpoch, true)]);
        }

        public Task<IReadOnlyDictionary<string, Verdict>> GetVerdictsAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException("Nobody has searched yet.");

        public Task<IReadOnlyList<ItemTexts>> ReadAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
        {
            Readings++;
            return Task.FromResult<IReadOnlyList<ItemTexts>>([new ItemTexts("1", "Rye bread", null, null)]);
        }
    }
}
