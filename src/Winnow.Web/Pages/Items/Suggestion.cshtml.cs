using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages.Items;

/// <summary>
/// <c>/items/{id}/suggestion</c>: have the verdict of a finished gist made again (003 FR-017). htmx gets the fresh fragment; without
/// JavaScript, GET asks first and POST goes back to the item page.
/// </summary>
public sealed class SuggestionModel(IItemRepository items, SuggestionService suggestions, ItemViewLoader loader, FragmentRenderer renderer) : PageModel
{
    public Item Item { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(id, cancellationToken) is not { Status: ItemStatus.Done } item)
        {
            return NotFound();
        }

        Item = item;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string id, CancellationToken cancellationToken)
    {
        switch (await suggestions.RequestAsync(id, cancellationToken))
        {
            case SuggestAgainOutcome.NotFound:
                return NotFound();
            case SuggestAgainOutcome.NotFinished:
                return StatusCode(StatusCodes.Status409Conflict);
        }

        if (!Request.Headers.ContainsKey("HX-Request"))
        {
            return RedirectToPage("/Items/Details", new { id });
        }

        return await loader.LoadAsync(id, cancellationToken) is { } view
            ? Content(await renderer.RenderItemAsync(view), "text/html")
            : NotFound();
    }
}
