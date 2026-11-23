using Winnow.Core.Items;

namespace Winnow.Core.Abstractions;

/// <summary>The durable work queue, backed by the item table (research R6).</summary>
public interface IItemQueue
{
    /// <summary>
    /// Atomically claims the oldest due item (queued, or in progress with an expired lease) for
    /// <paramref name="workerId"/>. Returns null when nothing is due. Exactly one caller wins each item.
    /// </summary>
    Task<Item?> ClaimNextAsync(string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken);

    /// <summary>
    /// When the next not-yet-due item becomes due (a backoff ends or a lease expires), or null if
    /// nothing is waiting. Lets idle workers sleep until then instead of polling.
    /// </summary>
    Task<DateTimeOffset?> GetNextDueAtAsync(CancellationToken cancellationToken);
}
