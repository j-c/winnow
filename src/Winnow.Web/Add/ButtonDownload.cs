using System.IO.Compression;

namespace Winnow.Web.Add;

/// <summary>
/// <c>/add-to-winnow.zip</c> (008 FR-018): the browser button of this version, to unpack and load by hand. It is the same for everybody and
/// holds nothing of the owner, but like every page it needs a session.
/// </summary>
public static class ButtonDownload
{
    private const string FileName = "add-to-winnow.zip";
    private const string Embedded = "button/"; // see Winnow.Web.csproj

    private static readonly Lazy<byte[]> Packed = new(Pack);

    public static IEndpointRouteBuilder MapButtonDownload(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/" + FileName, (HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-cache";
                return Results.File(Packed.Value, "application/zip", FileName);
            })
            .ExcludeFromDescription();
        return routes;
    }

    private static byte[] Pack()
    {
        var assembly = typeof(ButtonDownload).Assembly;
        using var packed = new MemoryStream();
        using (var zip = new ZipArchive(packed, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Embedded, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
            {
                using var file = assembly.GetManifestResourceStream(name)!;
                using var entry = zip.CreateEntry(name[Embedded.Length..]).Open();
                file.CopyTo(entry);
            }
        }

        return packed.ToArray();
    }
}
