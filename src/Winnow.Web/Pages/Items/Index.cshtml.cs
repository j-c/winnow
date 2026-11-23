using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Core.Items;

namespace Winnow.Web.Pages.Items;

/// <summary><c>POST /items</c>: submit a link. Invalid → the form again with a message; new or duplicate → the item's page.</summary>
public sealed class IndexModel(SubmissionService submissions) : PageModel
{
    [BindProperty]
    public string? Link { get; set; }

    public string? Error { get; private set; }

    public IActionResult OnGet() => Redirect("/");

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var result = await submissions.SubmitAsync(Link, cancellationToken);
        if (!result.IsValid)
        {
            Error = result.Error;
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }

        return RedirectToPage("/Items/Details", new { id = result.Item!.Id });
    }
}
