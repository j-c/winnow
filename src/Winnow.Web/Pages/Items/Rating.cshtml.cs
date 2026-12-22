using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Gists;
using Winnow.Core.Taste;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages.Items;

/// <summary>What the rating form sends: the whole rating as it is on the screen, each time.</summary>
public sealed class RatingForm
{
    /// <summary>The button that was tapped; null when only a reason changed, and then <see cref="Current"/> counts.</summary>
    public Verdict? Verdict { get; set; }

    public Verdict? Current { get; set; }

    public string? SuggestionId { get; set; }

    public List<RatingReason> Reasons { get; set; } = [];

    public string? Words { get; set; }
}

/// <summary>
/// <c>POST /items/{id}/rating</c>: agree, correct, or give a reason (003 FR-001 to FR-003). htmx gets the redrawn suggestion, a plain form goes
/// back to the item page.
/// </summary>
public sealed class RatingModel(RatingService ratings, ItemViewLoader loader, FragmentRenderer renderer) : PageModel
{
    public IActionResult OnGet(string id) => RedirectToPage("/Items/Details", new { id });

    public async Task<IActionResult> OnPostAsync(string id, [FromForm] RatingForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || (form.Verdict ?? form.Current) is not { } verdict)
        {
            return BadRequest();
        }

        return await ratings.RateAsync(id, new RatingInput(verdict, form.Reasons, form.Words, form.SuggestionId), cancellationToken) switch
        {
            RateOutcome.NotFound => NotFound(),
            RateOutcome.NotFinished => StatusCode(StatusCodes.Status409Conflict),
            RateOutcome.Invalid => BadRequest(),
            _ => await this.RedrawAsync(id, loader, renderer, cancellationToken),
        };
    }
}

/// <summary><c>POST /items/{id}/rating/remove</c>: the owner takes the rating back (003 FR-003).</summary>
public sealed class RatingRemoveModel(RatingService ratings, ItemViewLoader loader, FragmentRenderer renderer) : PageModel
{
    public IActionResult OnGet(string id) => RedirectToPage("/Items/Details", new { id });

    public async Task<IActionResult> OnPostAsync(string id, CancellationToken cancellationToken)
    {
        await ratings.RemoveAsync(id, cancellationToken);
        return await this.RedrawAsync(id, loader, renderer, cancellationToken);
    }
}

/// <summary>
/// <c>POST /items/{id}/watched</c>: the owner opened the video from Winnow, or sets the mark by hand (003 FR-005). Nothing is redrawn: the page
/// already shows what was tapped.
/// </summary>
public sealed class WatchedModel(RatingService ratings) : PageModel
{
    public IActionResult OnGet(string id) => RedirectToPage("/Items/Details", new { id });

    public async Task<IActionResult> OnPostAsync(string id, [FromForm] bool watched, CancellationToken cancellationToken)
    {
        if (!await ratings.SetWatchedAsync(id, watched, cancellationToken))
        {
            return NotFound();
        }

        return Request.Headers.ContainsKey("HX-Request") ? StatusCode(StatusCodes.Status204NoContent) : RedirectToPage("/Items/Details", new { id });
    }
}

internal static class RatingPages
{
    public static async Task<IActionResult> RedrawAsync(this PageModel page, string id, ItemViewLoader loader, FragmentRenderer renderer, CancellationToken cancellationToken)
    {
        if (!page.Request.Headers.ContainsKey("HX-Request"))
        {
            return page.RedirectToPage("/Items/Details", new { id });
        }

        return await loader.LoadAsync(id, cancellationToken) is { Gist: not null } view
            ? page.Content(await renderer.RenderVerdictAsync(view), "text/html")
            : page.NotFound();
    }
}
