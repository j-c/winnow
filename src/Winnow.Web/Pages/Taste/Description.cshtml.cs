using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Taste;

namespace Winnow.Web.Pages.Taste;

/// <summary><c>POST /taste/description</c>: save it (003 FR-024). An empty one is not saved; the way back to the default is offered instead.</summary>
public sealed class DescriptionModel(TasteDescriptionService description) : PageModel
{
    public DescriptionForm Form { get; private set; } = default!;

    public IActionResult OnGet() => Redirect("/taste");

    public async Task<IActionResult> OnPostAsync([FromForm] string? text, CancellationToken cancellationToken)
    {
        if (await description.SaveAsync(text, cancellationToken))
        {
            return Redirect("/taste");
        }

        var error = string.IsNullOrWhiteSpace(text)
            ? "An empty description says nothing about what is worth your time. Write something, or go back to the default."
            : $"That is too long: at most {TasteText.MaxLength} characters.";
        Form = new DescriptionForm(await description.GetAsync(cancellationToken), text ?? string.Empty, error);
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Page();
    }
}

/// <summary><c>/taste/description/reset</c>: asks, then goes back to the default (003 FR-025).</summary>
public sealed class ResetDescriptionModel(TasteDescriptionService description) : PageModel
{
    public CurrentTaste Current { get; private set; } = default!;

    public async Task OnGetAsync(CancellationToken cancellationToken) => Current = await description.GetAsync(cancellationToken);

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await description.ResetAsync(cancellationToken);
        return Redirect("/taste");
    }
}

/// <summary><c>/taste/ratings/clear</c>: asks, then forgets all ratings (003 FR-026).</summary>
public sealed class ClearRatingsModel(Winnow.Core.Abstractions.ITasteRepository taste) : PageModel
{
    public int Count { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) => Count = (await taste.ListRatingIdsAsync(cancellationToken)).Count;

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await taste.ForgetAllRatingsAsync(cancellationToken);
        return Redirect("/taste");
    }
}
