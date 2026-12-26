using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Items;

/// <summary>Asking for a gist to be made again (005 FR-019, FR-022a, FR-022b).</summary>
public sealed class ReprocessServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private readonly InMemoryItemRepository _items = new();
    private readonly RecordingItemEvents _events = new();
    private readonly Signal _signal = new();

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now.AddHours(1);
    }

    private sealed class Signal : IProcessingSignal
    {
        public long Version { get; private set; }

        public void Raise() => Version++;

        public Task WaitAsync(long sinceVersion, TimeSpan? timeout, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<ReprocessOutcome> AskAsync(string id = "item-1") => new ReprocessService(_items, _signal, _events, new FixedTime()).RequestAsync(id, Ct);

    private async Task<Item> AddAsync(bool done = true)
    {
        var item = Item.Create("item-1", YouTubeVideoId.FromValue("aaaaaaaaaaa"), "https://youtu.be/aaaaaaaaaaa", Now);
        item.Claim("w", Now.AddMinutes(5), Now);
        item.BeginSummarising(Now);
        if (done)
        {
            item.Complete(Now);
        }

        await _items.AddAsync(item, Ct);
        return item;
    }

    [Fact]
    public async Task Asking_wakes_a_worker_and_tells_open_pages()
    {
        var item = await AddAsync();

        Assert.Equal(ReprocessOutcome.Requested, await AskAsync());

        Assert.Equal((ReprocessState.Pending, Now.AddHours(1)), (item.ReprocessState, item.UpdatedAt));
        Assert.Equal(1, _signal.Version);
        Assert.Equal([new ItemChange("item-1", ItemChangeKind.Updated)], _events.Changes);
    }

    [Fact]
    public async Task Asking_twice_starts_it_once()
    {
        await AddAsync();

        await AskAsync();
        Assert.Equal(ReprocessOutcome.Requested, await AskAsync());

        Assert.Equal((1L, 1), (_signal.Version, _events.Changes.Count));
    }

    [Fact]
    public async Task After_a_failure_it_can_be_asked_for_again()
    {
        var item = await AddAsync();
        await AskAsync();
        item.ClaimReprocessing("w", Now.AddHours(2), Now.AddHours(1));
        item.FailReprocessing(FailureCode.ProviderUnavailable, Now.AddHours(1));

        Assert.Equal(ReprocessOutcome.Requested, await AskAsync());

        Assert.Equal((ReprocessState.Pending, 2L), (item.ReprocessState, _signal.Version));
    }

    [Fact]
    public async Task Only_a_finished_gist_that_is_there_can_be_made_again()
    {
        Assert.Equal(ReprocessOutcome.NotFound, await AskAsync());
        await AddAsync(done: false);
        Assert.Equal(ReprocessOutcome.NotFinished, await AskAsync());

        Assert.Equal(0, _signal.Version);
        Assert.Empty(_events.Changes);
    }
}
