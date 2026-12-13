using System.Threading.Channels;
using Winnow.Core.Abstractions;

namespace Winnow.Infrastructure.Processing;

/// <summary>
/// Broadcasts item changes to every open subscriber (research R6, R8). Each subscriber has a small bounded buffer
/// that drops its oldest change when full, so a stalled browser can never slow down processing. Dropping is safe
/// because a change only says "re-read this item".
/// </summary>
public sealed class InProcessItemEvents : IItemEvents
{
    public const int SubscriberBuffer = 256;

    private readonly Lock _gate = new();
    private List<Subscription> _subscribers = [];

    /// <summary>How many streams are currently open.</summary>
    public int SubscriberCount
    {
        get
        {
            lock (_gate)
            {
                return _subscribers.Count;
            }
        }
    }

    public void Publish(ItemChange change)
    {
        List<Subscription> snapshot;
        lock (_gate)
        {
            snapshot = _subscribers;
        }

        foreach (var subscriber in snapshot)
        {
            subscriber.Channel.Writer.TryWrite(change);
        }
    }

    public IItemSubscription Subscribe()
    {
        var subscription = new Subscription(this);
        lock (_gate)
        {
            _subscribers = [.. _subscribers, subscription];
        }

        return subscription;
    }

    private void Remove(Subscription subscription)
    {
        lock (_gate)
        {
            _subscribers = [.. _subscribers.Where(s => s != subscription)];
        }
    }

    private sealed class Subscription(InProcessItemEvents owner) : IItemSubscription
    {
        public Channel<ItemChange> Channel { get; } = System.Threading.Channels.Channel.CreateBounded<ItemChange>(
            new BoundedChannelOptions(SubscriberBuffer) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

        public IAsyncEnumerable<ItemChange> ReadAllAsync(CancellationToken cancellationToken) => Channel.Reader.ReadAllAsync(cancellationToken);

        public void Dispose()
        {
            owner.Remove(this);
            Channel.Writer.TryComplete();
        }
    }
}
