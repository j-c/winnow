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
    /// The same for a finished item whose suggestion is to be made again. Kept apart because it goes first: it takes seconds, and
    /// somebody is waiting for it (003 research R10).
    /// </summary>
    Task<Item?> ClaimNextSuggestionAsync(string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken);

    /// <summary>
    /// When the next not-yet-due item becomes due (a backoff ends or a lease expires), or null if
    /// nothing is waiting. Lets idle workers sleep until then instead of polling.
    /// </summary>
    Task<DateTimeOffset?> GetNextDueAtAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Extends the lease of an item <paramref name="workerId"/> still owns. False when it no longer does (deleted,
    /// taken over after an expiry): the worker should stop.
    /// </summary>
    Task<bool> RenewLeaseAsync(string itemId, string workerId, DateTimeOffset leaseExpiresAt, CancellationToken cancellationToken);

    /// <summary>
    /// At startup: puts every item left in progress by a previous run back in the queue, without counting an attempt.
    /// Suggestions that were being made are pending again. Returns the IDs of the items that were put back. Winnow runs one instance, so nothing in progress at startup is still being worked on.
    /// </summary>
    Task<IReadOnlyList<string>> RecoverInterruptedAsync(CancellationToken cancellationToken);
}
