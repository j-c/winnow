using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Items;

public sealed class RetryServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private readonly InMemoryItemRepository _items = new();
    private readonly RecordingItemEvents _events = new();
    private readonly CountingSignal _signal = new();
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private RetryService Service() => new(_items, _signal, _events, new FixedTime());

    private async Task<Item> AddAsync(Action<Item>? configure = null)
    {
        var item = Item.Create("item-1", YouTubeVideoId.FromValue("dQw4w9WgXcQ"), "https://youtu.be/dQw4w9WgXcQ", Now);
        item.Claim("worker-1", Now.AddMinutes(15), Now);
        configure?.Invoke(item);
        await _items.AddAsync(item, Ct);
        return item;
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now.AddMinutes(5);
    }

    private sealed class CountingSignal : IProcessingSignal
    {
        public int Raised { get; private set; }

        public long Version => Raised;

        public void Raise() => Raised++;

        public Task WaitAsync(long sinceVersion, TimeSpan? timeout, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    [Fact]
    public async Task A_failed_item_goes_back_to_the_queue_and_a_worker_is_woken()
    {
        await AddAsync(i => i.Fail(FailureCode.ProviderUnavailable, "down", Now));

        var outcome = await Service().RetryAsync("item-1", Ct);

        Assert.Equal(RetryOutcome.Queued, outcome);
        var stored = await _items.GetAsync("item-1", Ct);
        Assert.Equal(ItemStatus.Queued, stored!.Status);
        Assert.Equal(0, stored.Attempts);
        Assert.Null(stored.FailureCode);
        Assert.Equal(1, _signal.Raised);
        Assert.Contains(_events.Changes, c => c.ItemId == "item-1");
    }

    [Fact]
    public async Task A_failed_item_that_is_not_marked_temporary_can_still_be_retried_on_request()
    {
        await AddAsync(i => i.Fail(FailureCode.NoCaptions, "none", Now));

        Assert.Equal(RetryOutcome.Queued, await Service().RetryAsync("item-1", Ct));
    }

    [Fact]
    public async Task An_item_that_has_not_failed_is_left_alone()
    {
        await AddAsync();

        var outcome = await Service().RetryAsync("item-1", Ct);

        Assert.Equal(RetryOutcome.NotFailed, outcome);
        Assert.Equal(0, _signal.Raised);
        Assert.Empty(_events.Changes);
    }

    [Fact]
    public async Task An_unknown_item_is_reported()
    {
        Assert.Equal(RetryOutcome.NotFound, await Service().RetryAsync("nope", Ct));
    }
}
