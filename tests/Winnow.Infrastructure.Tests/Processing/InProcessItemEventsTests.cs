using Microsoft.Extensions.Time.Testing;
using Winnow.Core.Abstractions;
using Winnow.Infrastructure.Processing;

namespace Winnow.Infrastructure.Tests.Processing;

public sealed class InProcessItemEventsTests
{
    private static ItemChange Change(int n) => new($"item-{n}", ItemChangeKind.Updated);

    private static async Task<List<ItemChange>> Take(IItemSubscription subscription, int count)
    {
        var list = new List<ItemChange>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await foreach (var change in subscription.ReadAllAsync(timeout.Token))
        {
            list.Add(change);
            if (list.Count == count)
            {
                break;
            }
        }

        return list;
    }

    [Fact]
    public async Task Every_subscriber_gets_every_change_in_order()
    {
        var events = new InProcessItemEvents();
        using var a = events.Subscribe();
        using var b = events.Subscribe();

        for (var i = 0; i < 20; i++)
        {
            events.Publish(Change(i));
        }

        Assert.Equal(Enumerable.Range(0, 20).Select(Change), await Take(a, 20));
        Assert.Equal(Enumerable.Range(0, 20).Select(Change), await Take(b, 20));
    }

    [Fact]
    public async Task A_subscriber_sees_only_changes_published_after_it_subscribed()
    {
        var events = new InProcessItemEvents();
        events.Publish(Change(1));
        using var late = events.Subscribe();

        events.Publish(Change(2));

        Assert.Equal([Change(2)], await Take(late, 1));
    }

    [Fact]
    public async Task A_slow_subscriber_drops_its_oldest_changes_and_never_blocks_the_publisher()
    {
        var events = new InProcessItemEvents();
        using var slow = events.Subscribe();
        var total = InProcessItemEvents.SubscriberBuffer * 4;

        var publish = Task.Run(() =>
        {
            for (var i = 0; i < total; i++)
            {
                events.Publish(Change(i));
            }
        }, TestContext.Current.CancellationToken);
        await publish.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var received = await Take(slow, InProcessItemEvents.SubscriberBuffer);
        Assert.Equal(Change(total - 1), received[^1]);
        Assert.Equal(Change(total - InProcessItemEvents.SubscriberBuffer), received[0]);
        Assert.Equal(received.OrderBy(c => int.Parse(c.ItemId[5..])), received);
    }

    [Fact]
    public async Task A_fast_subscriber_is_unaffected_by_a_slow_one()
    {
        var events = new InProcessItemEvents();
        using var slow = events.Subscribe();
        using var fast = events.Subscribe();

        for (var i = 0; i < 1000; i++)
        {
            events.Publish(Change(i));
        }

        var all = await Take(fast, InProcessItemEvents.SubscriberBuffer);
        Assert.Equal(Change(999), all[^1]);
        Assert.NotEmpty(await Take(slow, 1));
    }

    [Fact]
    public async Task Disposing_a_subscription_ends_its_stream_and_stops_delivery()
    {
        var events = new InProcessItemEvents();
        var subscription = events.Subscribe();
        events.Publish(Change(1));

        subscription.Dispose();
        events.Publish(Change(2));

        Assert.Equal([Change(1)], await Take(subscription, 5));
    }

    [Fact]
    public async Task Reading_stops_when_cancelled()
    {
        var events = new InProcessItemEvents();
        using var subscription = events.Subscribe();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var unused in subscription.ReadAllAsync(cts.Token))
            {
            }
        });
    }

    [Fact]
    public void Publishing_with_no_subscribers_is_fine()
    {
        new InProcessItemEvents().Publish(Change(1));
    }

    [Fact]
    public async Task Concurrent_publishers_and_subscribers_do_not_lose_changes_within_the_buffer()
    {
        var events = new InProcessItemEvents();
        using var subscription = events.Subscribe();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(
            () =>
            {
                using var extra = events.Subscribe();
                for (var i = 0; i < 25; i++)
                {
                    events.Publish(Change(t * 100 + i));
                }
            },
            TestContext.Current.CancellationToken)));

        Assert.Equal(200, (await Take(subscription, 200)).Count);
    }
}

public sealed class ProcessingSignalTests
{
    [Fact]
    public async Task Raising_wakes_a_waiter()
    {
        var signal = new ProcessingSignal(TimeProvider.System);
        var version = signal.Version;
        var waiting = signal.WaitAsync(version, null, TestContext.Current.CancellationToken);
        Assert.False(waiting.IsCompleted);

        signal.Raise();

        await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(version + 1, signal.Version);
    }

    [Fact]
    public async Task A_signal_raised_after_reading_the_version_is_not_missed()
    {
        var signal = new ProcessingSignal(TimeProvider.System);
        var seen = signal.Version;
        signal.Raise();

        await signal.WaitAsync(seen, null, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task One_raise_wakes_every_waiter()
    {
        var signal = new ProcessingSignal(TimeProvider.System);
        var waiters = Enumerable.Range(0, 3).Select(_ => signal.WaitAsync(signal.Version, null, TestContext.Current.CancellationToken)).ToList();

        signal.Raise();

        await Task.WhenAll(waiters).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_wait_ends_when_its_timeout_passes_on_the_clock()
    {
        var clock = new FakeTimeProvider();
        var signal = new ProcessingSignal(clock);
        var waiting = signal.WaitAsync(signal.Version, TimeSpan.FromMinutes(10), TestContext.Current.CancellationToken);

        clock.Advance(TimeSpan.FromMinutes(9));
        Assert.False(waiting.IsCompleted);
        clock.Advance(TimeSpan.FromMinutes(2));

        await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_wait_ends_when_cancelled()
    {
        var signal = new ProcessingSignal(TimeProvider.System);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => signal.WaitAsync(signal.Version, null, cts.Token));
    }
}
