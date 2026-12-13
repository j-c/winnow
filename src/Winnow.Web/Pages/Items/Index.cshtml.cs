using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Winnow.Core.Items;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages.Items;

/// <summary><c>POST /items</c>: submit a link. Invalid → the form again with a message; new or duplicate → the item's page.</summary>
public sealed class IndexModel(SubmissionService submissions, ItemViewLoader loader, LibraryPageLoader library) : PageModel
{
    [BindProperty]
    public string? Link { get; set; }

    public string? Error { get; private set; }

    /// <summary><c>GET /items?cursor=…</c>: the next page of library rows for htmx. Without a cursor there is nothing to show here.</summary>
    public async Task<IActionResult> OnGetAsync(string? cursor, CancellationToken cancellationToken)
    {
        if (!Request.Query.ContainsKey("cursor"))
        {
            return Redirect("/");
        }

        if (!LibraryCursor.TryDecode(cursor, out var beforeId))
        {
            return BadRequest();
        }

        return Partial("_Rows", await library.LoadAsync(beforeId, cancellationToken));
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var result = await submissions.SubmitAsync(Link, cancellationToken);
        var fromHtmx = Request.Headers.ContainsKey("HX-Request");
        if (!result.IsValid)
        {
            Error = result.Error;
            if (fromHtmx)
            {
                // htmx does not swap error statuses, so the form is returned as an ordinary answer.
                var data = new ViewDataDictionary<string?>(ViewData, Link) { ["SubmitError"] = Error };
                return new PartialViewResult { ViewName = "_SubmitBox", ViewData = data };
            }

            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }

        if (fromHtmx && !result.Duplicate)
        {
            return Partial("_Submitted", await loader.LoadAsync(result.Item!, cancellationToken));
        }

        var target = Url.Page("/Items/Details", new { id = result.Item!.Id })!;
        if (fromHtmx)
        {
            Response.Headers["HX-Redirect"] = target;
            return new EmptyResult();
        }

        return Redirect(target);
    }
}
