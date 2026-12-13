using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Web.Components;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages.Items;

public sealed class DetailsModel(ItemViewLoader loader) : PageModel
{
    public ItemView View { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        if (await loader.LoadAsync(id, cancellationToken) is not { } view)
        {
            return NotFound();
        }

        View = view;
        return Page();
    }
}
