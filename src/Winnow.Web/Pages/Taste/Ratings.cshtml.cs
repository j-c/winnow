using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Taste;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages.Taste;

/// <summary><c>GET /taste/ratings?cursor=…</c>: the next page of ratings.</summary>
public sealed class RatingsModel(RatingsPageLoader ratings) : PageModel
{
    public RatingsPage Ratings { get; private set; } = new([], null);

    public async Task<IActionResult> OnGetAsync(string? cursor, CancellationToken cancellationToken)
    {
        if (cursor is null)
        {
            return Redirect("/taste");
        }

        if (!RatingCursor.TryDecode(cursor, out var before))
        {
            return BadRequest();
        }

        Ratings = await ratings.LoadAsync(before, RatingCursor.DefaultPageSize, cancellationToken);
        return Request.Headers.ContainsKey("HX-Request") ? Partial("_Ratings", Ratings) : Page();
    }
}
