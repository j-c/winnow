using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Web.Components;

namespace Winnow.Web.Rendering;

/// <summary>Reads an item with what its fragment needs: the gist and transcript once it is done.</summary>
public sealed class ItemViewLoader(IItemRepository items)
{
    public async Task<ItemView?> LoadAsync(string id, CancellationToken cancellationToken)
    {
        var item = await items.GetAsync(id, cancellationToken);
        return item is null ? null : await LoadAsync(item, cancellationToken);
    }

    public async Task<ItemView> LoadAsync(Item item, CancellationToken cancellationToken)
    {
        if (item.Status != ItemStatus.Done)
        {
            return new ItemView(item);
        }

        var gist = await items.GetGistAsync(item.Id, cancellationToken);
        var transcript = await items.GetTranscriptAsync(item.Id, cancellationToken);
        return new ItemView(item, gist, transcript);
    }

    /// <summary>What a library row needs: the gist (for the verdict) but not the transcript.</summary>
    public async Task<ItemView> LoadRowAsync(Item item, CancellationToken cancellationToken) =>
        item.Status == ItemStatus.Done
            ? new ItemView(item, await items.GetGistAsync(item.Id, cancellationToken))
            : new ItemView(item);
}
