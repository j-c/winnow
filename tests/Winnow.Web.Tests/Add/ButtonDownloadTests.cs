using System.IO.Compression;
using System.Net;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests.Add;

/// <summary>The browser button, as it is downloaded from the settings (008 FR-018, FR-019).</summary>
public sealed class ButtonDownloadTests
{
    private const string Address = "/add-to-winnow.zip";

    private static readonly string Source = Path.Combine(RepoPaths.Root, "ui", "extension");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task It_is_every_file_of_the_button_unchanged_and_without_a_folder()
    {
        using var app = new WinnowAppFactory();

        using var response = await app.CreateBrowser().GetAsync(Address, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("add-to-winnow.zip", response.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString()); // after an update it is the button of the new version
        await using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync(Ct));
        Assert.Equal(Directory.GetFiles(Source).Select(Path.GetFileName).Order(StringComparer.Ordinal), zip.Entries.Select(e => e.FullName));
        foreach (var entry in zip.Entries)
        {
            using var content = new MemoryStream();
            await using (var packed = await entry.OpenAsync(Ct))
            {
                await packed.CopyToAsync(content, Ct);
            }

            Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(Source, entry.FullName), Ct), content.ToArray());
        }
    }

    /// <summary>001 FR-030: whoever is not signed in gets nothing but the way to the sign-in, and the download after it.</summary>
    [Fact]
    public async Task It_needs_a_session()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var browser = app.CreateBrowser();

        using var before = await browser.GetAsync(Address, Ct);
        using var signIn = await browser.LoginAsync(Address);
        using var after = await browser.GetAsync(Address, Ct);

        Assert.True(before.IsRedirectTo("/login?returnUrl=%2Fadd-to-winnow.zip"), $"{before.StatusCode} {before.Headers.Location}");
        Assert.True(signIn.IsRedirectTo(Address), $"{signIn.StatusCode} {signIn.Headers.Location}");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    public async Task Without_a_session_a_provider_is_asked_first()
    {
        await using var provider = new FakeOidcProvider();
        await provider.StartAsync();
        using var app = new WinnowAppFactory().WithProvider(provider, "http://winnow.example.com");

        using var answer = await app.CreateBrowser().GetAsync(Address, Ct);

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.StartsWith(provider.Authority, answer.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }
}
