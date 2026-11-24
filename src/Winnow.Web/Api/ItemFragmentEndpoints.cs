using Winnow.Web.Rendering;

namespace Winnow.Web.Api;

/// <summary>HTML fragments for htmx: the item's current status/gist, and its transcript once it exists.</summary>
public static class ItemFragmentEndpoints
{
    public static IEndpointRouteBuilder MapItemFragments(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/items/{id}/status", async (string id, string? view, ItemViewLoader loader, FragmentRenderer renderer, CancellationToken ct) =>
            await loader.LoadAsync(id, ct) is { } loaded
                ? Results.Content(view == "row" ? await renderer.RenderRowAsync(loaded) : await renderer.RenderItemAsync(loaded), "text/html")
                : Problems.NotFound());
        routes.MapGet("/items/{id}/transcript", async (string id, ItemViewLoader loader, FragmentRenderer renderer, CancellationToken ct) =>
            await loader.LoadAsync(id, ct) is { } view
                ? Results.Content(await renderer.RenderTranscriptAsync(view), "text/html")
                : Problems.NotFound());
        return routes;
    }
}
