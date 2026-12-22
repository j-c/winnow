using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Infrastructure.Processing;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages.Taste;

/// <summary><c>/taste/check</c>: what a check would do, its progress, and the result (003 US5). POST starts one.</summary>
public sealed class CheckModel(CheckViewLoader loader, TasteCheckRunner runner) : PageModel
{
    public TasteCheckView View { get; private set; } = default!;

    public async Task OnGetAsync(CancellationToken cancellationToken) => View = await loader.LoadAsync(cancellationToken);

    /// <summary>Also when one is running already or nothing is rated: the page that follows shows which.</summary>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await runner.TryStartAsync(cancellationToken);
        return this.ToCheckPage();
    }
}

/// <summary><c>POST /taste/check/stop</c>: stop the running check (003 FR-033).</summary>
public sealed class StopCheckModel(TasteCheckRunner runner) : PageModel
{
    public IActionResult OnGet() => Redirect("/taste/check");

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await runner.StopCheckAsync(cancellationToken);
        return this.ToCheckPage();
    }
}

internal static class CheckPageResult
{
    /// <summary>The whole page is loaded again, also for htmx: it opens a live stream only while a check is running.</summary>
    public static IActionResult ToCheckPage(this PageModel page)
    {
        if (!page.Request.Headers.ContainsKey("HX-Request"))
        {
            return new RedirectResult("/taste/check");
        }

        page.Response.Headers["HX-Redirect"] = "/taste/check";
        return new StatusCodeResult(StatusCodes.Status204NoContent);
    }
}
