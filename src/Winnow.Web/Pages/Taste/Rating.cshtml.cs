using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Abstractions;
using Winnow.Core.Taste;
using Winnow.Web.Pages.Items;

namespace Winnow.Web.Pages.Taste;

/// <summary><c>/taste/ratings/{ratingId}</c>: correct or remove one rating, also when its gist was deleted (003 FR-026).</summary>
public sealed class RatingModel(ITasteRepository taste, RatingService ratings) : PageModel
{
    public RatedItem Rated { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync(string ratingId, CancellationToken cancellationToken)
    {
        if ((await taste.ListRatedAsync([ratingId], cancellationToken)).SingleOrDefault() is not { } rated)
        {
            return NotFound();
        }

        Rated = rated;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string ratingId, [FromForm] RatingForm form, [FromForm] bool watched, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || form.Verdict is not { } verdict)
        {
            return BadRequest();
        }

        return await ratings.CorrectAsync(ratingId, new RatingInput(verdict, form.Reasons, form.Words, Watched: watched), cancellationToken) switch
        {
            RateOutcome.NotFound => NotFound(),
            RateOutcome.Invalid => BadRequest(),
            _ => Redirect("/taste"),
        };
    }

    public async Task<IActionResult> OnPostRemoveAsync(string ratingId, CancellationToken cancellationToken) =>
        await taste.ForgetRatingAsync(ratingId, cancellationToken) ? Redirect("/taste") : NotFound();
}
