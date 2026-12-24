using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Taste;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages.Taste;

/// <summary>What the description form shows.</summary>
/// <param name="Text">What is in the field: the stored text, or what could not be saved.</param>
public sealed record DescriptionForm(CurrentTaste Current, string Text, string? Error = null);

/// <summary><c>/taste</c>: everything Winnow knows about the owner's taste (003 US4).</summary>
public sealed class IndexModel(TasteDescriptionService description, RatingsPageLoader ratings) : PageModel
{
    public DescriptionForm Description { get; private set; } = default!;

    public RatingsPage Ratings { get; private set; } = new([], null);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var current = await description.GetAsync(cancellationToken);
        Description = new DescriptionForm(current, current.Text);
        Ratings = await ratings.LoadAsync(null, RatingCursor.DefaultPageSize, cancellationToken);
    }
}
