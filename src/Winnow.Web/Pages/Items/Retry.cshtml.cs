using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Items;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages.Items;

/// <summary><c>POST /items/{id}/retry</c>: put a failed item back in the queue. htmx gets the fresh fragment; a plain form is sent to the item page.</summary>
public sealed class RetryModel(RetryService retries, ItemViewLoader loader, FragmentRenderer renderer) : PageModel
{
    public IActionResult OnGet(string id) => RedirectToPage("/Items/Details", new { id });

    public async Task<IActionResult> OnPostAsync(string id, string? view, CancellationToken cancellationToken)
    {
        switch (await retries.RetryAsync(id, cancellationToken))
        {
            case RetryOutcome.NotFound:
                return NotFound();
            case RetryOutcome.NotFailed:
                return StatusCode(StatusCodes.Status409Conflict);
        }

        if (!Request.Headers.ContainsKey("HX-Request"))
        {
            return RedirectToPage("/Items/Details", new { id });
        }

        var current = await loader.LoadAsync(id, cancellationToken);
        if (current is null)
        {
            return NotFound();
        }

        return Content(view == "row" ? await renderer.RenderRowAsync(current) : await renderer.RenderItemAsync(current), "text/html");
    }
}
