namespace Winnow.Core.Abstractions;

public enum ItemChangeKind
{
    Updated,
    Deleted,

    /// <summary>Not an item: the check of the owner's taste with this ID went on or ended (003 FR-033).</summary>
    CheckProgress,
}

/// <summary>An item changed (status, details, gist) or was deleted. Subscribers re-read current state.</summary>
public sealed record ItemChange(string ItemId, ItemChangeKind Kind);

/// <summary>
/// In-process broadcast of item changes, published after the database commit (research R6).
/// Another transport (queue, Redis, ...) can implement this later without changing callers.
/// </summary>
public interface IItemEvents
{
    void Publish(ItemChange change);

    IItemSubscription Subscribe();
}

public interface IItemSubscription : IDisposable
{
    IAsyncEnumerable<ItemChange> ReadAllAsync(CancellationToken cancellationToken);
}
