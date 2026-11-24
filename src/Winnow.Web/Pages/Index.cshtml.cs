using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Web.Rendering;

namespace Winnow.Web.Pages;

/// <summary>The home page: the submit box and the library, newest first. Rows still in progress update live.</summary>
public sealed class IndexModel(LibraryPageLoader library) : PageModel
{
    public LibraryPage Library { get; private set; } = new([], null);

    public async Task OnGetAsync(CancellationToken cancellationToken) => Library = await library.LoadAsync(null, cancellationToken);
}
