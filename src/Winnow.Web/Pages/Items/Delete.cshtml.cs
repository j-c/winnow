using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;

namespace Winnow.Web.Pages.Items;

/// <summary><c>/items/{id}/delete</c>: a confirmation page (GET), then the deletion (POST) (FR-023).</summary>
public sealed class DeleteModel(IItemRepository items, DeleteService deletes) : PageModel
{
    public Item Item { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(id, cancellationToken) is not { } item)
        {
            return NotFound();
        }

        Item = item;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string id, CancellationToken cancellationToken) =>
        await deletes.DeleteAsync(id, cancellationToken) ? Redirect("/") : NotFound();
}
