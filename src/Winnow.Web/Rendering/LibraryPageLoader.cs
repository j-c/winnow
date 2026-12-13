using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Web.Components;

namespace Winnow.Web.Rendering;

/// <summary>One page of the library, newest first, and the cursor for the next (FR-021).</summary>
public sealed record LibraryPage(IReadOnlyList<ItemView> Rows, string? NextCursor);

public sealed class LibraryPageLoader(IItemRepository items, ItemViewLoader loader)
{
    public async Task<LibraryPage> LoadAsync(string? beforeId, CancellationToken cancellationToken)
    {
        // One extra row tells whether there is another page.
        var found = await items.ListNewestFirstAsync(beforeId, LibraryCursor.DefaultPageSize + 1, cancellationToken);
        var pageItems = found.Take(LibraryCursor.DefaultPageSize).ToList();
        List<ItemView> rows = [];
        foreach (var item in pageItems)
        {
            rows.Add(await loader.LoadRowAsync(item, cancellationToken));
        }

        return new LibraryPage(rows, found.Count > LibraryCursor.DefaultPageSize ? LibraryCursor.Encode(pageItems[^1].Id) : null);
    }
}
