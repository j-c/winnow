using Winnow.Core.Abstractions;

namespace Winnow.Core.Items;

public enum ReprocessOutcome
{
    Requested,
    NotFound,
    NotFinished,
}

/// <summary>The owner asks for a whole gist to be made again (005 FR-019). A worker makes it (<see cref="Reprocessor"/>); the old one stays until then.</summary>
public sealed class ReprocessService(IItemRepository items, IProcessingSignal signal, IItemEvents events, TimeProvider time)
{
    public async Task<ReprocessOutcome> RequestAsync(string itemId, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(itemId, cancellationToken) is not { } item)
        {
            return ReprocessOutcome.NotFound;
        }

        if (item.Status != ItemStatus.Done)
        {
            return ReprocessOutcome.NotFinished;
        }

        if (item.ReprocessState != ReprocessState.Pending)
        {
            item.RequestReprocessing(time.GetUtcNow());
            if (await items.RequestReprocessingAsync(item, cancellationToken))
            {
                signal.Raise();
                events.Publish(new ItemChange(item.Id, ItemChangeKind.Updated));
            }
        }

        return ReprocessOutcome.Requested;
    }
}
