using Winnow.Core.Abstractions;

namespace Winnow.Core.Items;

/// <summary>
/// Removes an item with its transcript and gist, stopping any work still running on it (FR-023). The rating of a rated item is kept unless
/// the owner wants it forgotten too (003 FR-008).
/// </summary>
public sealed class DeleteService(IItemRepository items, ITasteRepository taste, IProcessingCancellation cancellation, IItemEvents events, TimeProvider time)
{
    /// <returns>False when there was no such item.</returns>
    public async Task<bool> DeleteAsync(string id, bool forgetRating, CancellationToken cancellationToken)
    {
        // Stop the work first, so it does not keep calling the model for an item that is going away. A result that
        // arrives anyway finds no item and is discarded by the processor.
        cancellation.Cancel(id);
        var kept = !forgetRating && await taste.RemoveKeepingRatingAsync(id, time.GetUtcNow(), cancellationToken);
        if (!kept && !await items.DeleteAsync(id, cancellationToken))
        {
            return false;
        }

        events.Publish(new ItemChange(id, ItemChangeKind.Deleted));
        return true;
    }
}
