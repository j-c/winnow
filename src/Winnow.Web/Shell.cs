using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace Winnow.Web;

/// <summary>
/// Serves the web interface (spec 004, contracts/ui.md): its files to everyone, because they hold nothing of the owner, and its one page
/// for every address, only with a session. The files are built from <c>ui/</c> into <c>wwwroot/</c>.
/// </summary>
public static class Shell
{
    private const string PageFile = "index.html";
    private const string HashedFiles = "/assets";

    /// <summary>
    /// Scripts, styles and connections only from Winnow itself, and pictures also from YouTube (research R14). YouTube's player may stand in
    /// a frame, from which it cannot reach the page (006 FR-032). There is no rule for form targets: it would stop the sign-out at a provider.
    /// </summary>
    private const string Policy =
        "default-src 'self'; img-src 'self' https://*.ytimg.com; frame-src https://www.youtube-nocookie.com; object-src 'none'; base-uri 'none'; frame-ancestors 'self'";

    /// <summary>
    /// The addresses of contracts/ui.md. Others get the page as well, which says that there is no such page. Which groups of the settings
    /// there are only the interface knows (spec 010), so every address of a group answers, and the page says when there is no such group.
    /// </summary>
    private static readonly string[] Pages =
        ["/", "/items/{id}", "/settings", "/settings/{group}", "/taste/ratings", "/taste/ratings/{ratingId}", "/taste/check"];

    public static IApplicationBuilder UseSecurityPolicy(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy = Policy;
            return next(context);
        });

    /// <summary>Everything but the page. A name with a hash in it always means the same content, so browsers may keep the file.</summary>
    public static IApplicationBuilder UseInterfaceFiles(this IApplicationBuilder app)
    {
        app.UseWhen(
            context => !context.Request.Path.Equals("/" + PageFile, StringComparison.OrdinalIgnoreCase),
            files => files.UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = file => file.Context.Response.Headers.CacheControl =
                    file.Context.Request.Path.StartsWithSegments(HashedFiles) ? "public, max-age=31536000, immutable" : "no-cache",
            }));

        // Not an endpoint: files are only served where none matches. A missing one is no reason to sign in.
        return app.Use((context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments(HashedFiles))
            {
                return next(context);
            }

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });
    }

    public static IEndpointRouteBuilder MapInterface(this IEndpointRouteBuilder routes)
    {
        foreach (var address in Pages)
        {
            routes.MapGet(address, (HttpContext context, IWebHostEnvironment environment) => Page(context, environment, StatusCodes.Status200OK))
                .ExcludeFromDescription();
        }

        routes.MapGet("/{**address:nonfile}", (HttpContext context, IWebHostEnvironment environment) => Page(context, environment, StatusCodes.Status404NotFound))
            .WithOrder(int.MaxValue)
            .ExcludeFromDescription();
        return routes;
    }

    private static IResult Page(HttpContext context, IWebHostEnvironment environment, int status)
    {
        IFileInfo page = environment.WebRootFileProvider.GetFileInfo(PageFile);
        if (!page.Exists)
        {
            return Results.Text("The web interface is not built. Run scripts/build-ui.sh.", statusCode: StatusCodes.Status500InternalServerError);
        }

        context.Response.Headers.CacheControl = "no-cache";
        context.Response.StatusCode = status;
        var tag = new EntityTagHeaderValue($"\"{page.LastModified.ToUnixTimeMilliseconds():x}-{page.Length:x}\"");
        return status == StatusCodes.Status200OK
            ? Results.Stream(page.CreateReadStream(), "text/html; charset=utf-8", lastModified: page.LastModified, entityTag: tag)
            : Results.Stream(page.CreateReadStream(), "text/html; charset=utf-8");
    }
}
