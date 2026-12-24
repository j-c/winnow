using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Taste;

namespace Winnow.Web.Pages.Items;

/// <summary><c>/items/{id}/delete</c>: a confirmation page (GET), then the deletion (POST) (FR-023).</summary>
public sealed class DeleteModel(IItemRepository items, ITasteRepository taste, DeleteService deletes) : PageModel
{
    public Item Item { get; private set; } = default!;

    /// <summary>The owner's rating, which is kept unless they say otherwise (003 FR-008).</summary>
    public Rating? Rating { get; private set; }

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(id, cancellationToken) is not { } item)
        {
            return NotFound();
        }

        Item = item;
        Rating = await taste.GetRatingAsync(id, cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string id, [FromForm] bool forget, CancellationToken cancellationToken) =>
        await deletes.DeleteAsync(id, forget, cancellationToken) ? Redirect("/") : NotFound();
}
