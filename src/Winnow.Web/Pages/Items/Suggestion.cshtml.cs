using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Taste;

namespace Winnow.Web.Pages.Items;

/// <summary>
/// <c>/items/{id}/suggestion</c>: have the verdict of a finished gist made again (003 FR-017). POST goes back to the item page, which
/// waits for the new suggestion; without JavaScript, GET asks first.
/// </summary>
public sealed class SuggestionModel(IItemRepository items, SuggestionService suggestions) : PageModel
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

        // The whole page is loaded again, also for htmx: the live stream of a page is closed once its gist is finished, and a page that
        // waits for a suggestion opens a new one.
        if (!Request.Headers.ContainsKey("HX-Request"))
        {
            return RedirectToPage("/Items/Details", new { id });
        }

        Response.Headers["HX-Redirect"] = $"/items/{id}";
        return StatusCode(StatusCodes.Status204NoContent);
    }
}
