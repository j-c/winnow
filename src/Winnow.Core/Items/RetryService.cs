using Winnow.Core.Abstractions;

namespace Winnow.Core.Items;

public enum RetryOutcome
{
    Queued,
    NotFound,
    NotFailed,
}

/// <summary>Puts a failed item back in the queue with a clean slate (FR-008).</summary>
public sealed class RetryService(IItemRepository items, IProcessingSignal signal, IItemEvents events, TimeProvider time)
{
    public async Task<RetryOutcome> RetryAsync(string id, CancellationToken cancellationToken)
    {
        var item = await items.GetAsync(id, cancellationToken);
        if (item is null)
        {
            return RetryOutcome.NotFound;
        }

        if (item.Status != ItemStatus.Failed)
        {
            return RetryOutcome.NotFailed;
        }

        item.Retry(time.GetUtcNow());
        await items.UpdateAsync(item, cancellationToken);

        // After the commit: wake a worker and tell open pages.
        signal.Raise();
        events.Publish(new ItemChange(item.Id, ItemChangeKind.Updated));
        return RetryOutcome.Queued;
    }
}
