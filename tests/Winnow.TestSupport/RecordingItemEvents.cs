using Winnow.Core.Abstractions;

namespace Winnow.TestSupport;

/// <summary>Records published changes and the item status at the moment each was published.</summary>
public sealed class RecordingItemEvents : IItemEvents
{
    private readonly List<ItemChange> _changes = [];
    private readonly Lock _gate = new();

    public IReadOnlyList<ItemChange> Changes
    {
        get
        {
            lock (_gate)
            {
                return [.. _changes];
            }
        }
    }

    public void Publish(ItemChange change)
    {
        lock (_gate)
        {
            _changes.Add(change);
        }
    }

    public IItemSubscription Subscribe() => throw new NotSupportedException("Use InProcessItemEvents to test subscribers.");
}
