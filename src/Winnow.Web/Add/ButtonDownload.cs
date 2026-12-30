using System.IO.Compression;
using System.Text.Json;

namespace Winnow.Web.Add;

/// <summary>
/// <c>/add-to-winnow.zip</c> (008 FR-017, FR-018): the browser button of this version, to unpack and load by hand. It brings the address that
/// it was downloaded from, and nothing else of the owner. Like every page it needs a session.
/// </summary>
public static class ButtonDownload
{
    private const string FileName = "add-to-winnow.zip";
    private const string Embedded = "button/"; // see Winnow.Web.csproj
    private const string Home = "home.json";

    public static IEndpointRouteBuilder MapButtonDownload(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/" + FileName, (HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-cache";
                return Results.File(Pack(AddressOf(context.Request)), "application/zip", FileName);
            })
            .ExcludeFromDescription();
        return routes;
    }

    /// <summary>
    /// Behind a proxy that Winnow was not told about, only the browser knows the address. It names the page that led here, and vouches that
    /// this was one of Winnow's own: the address of a foreign website must not get into the button.
    /// </summary>
    private static string AddressOf(HttpRequest request) =>
        request.Headers["Sec-Fetch-Site"] == "same-origin" && request.GetTypedHeaders().Referer is { IsAbsoluteUri: true } page
            ? page.GetLeftPart(UriPartial.Authority)
            : $"{request.Scheme}://{request.Host}";

    private static byte[] Pack(string address)
    {
        var assembly = typeof(ButtonDownload).Assembly;
        using var packed = new MemoryStream();
        using (var zip = new ZipArchive(packed, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Embedded, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
            {
                var file = name[Embedded.Length..];
                using var entry = zip.CreateEntry(file).Open();
                if (file == Home)
                {
                    JsonSerializer.Serialize(entry, new { address });
                    continue;
                }

                using var content = assembly.GetManifestResourceStream(name)!;
                content.CopyTo(entry);
            }
        }

        return packed.ToArray();
    }
}
