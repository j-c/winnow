using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests.Add;

/// <summary>The browser button, as it is downloaded from the settings (008 FR-018, FR-019).</summary>
public sealed class ButtonDownloadTests
{
    private const string Address = "/add-to-winnow.zip";
    private const string Home = "home.json";

    private static readonly string Source = Path.Combine(RepoPaths.Root, "ui", "extension");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task It_is_every_file_of_the_button_without_a_folder_and_only_the_address_is_new()
    {
        using var app = new WinnowAppFactory();

        using var response = await app.CreateBrowser().GetAsync(Address, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("add-to-winnow.zip", response.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString()); // after an update it is the button of the new version
        await using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync(Ct));
        Assert.Equal(Directory.GetFiles(Source).Select(Path.GetFileName).Order(StringComparer.Ordinal), zip.Entries.Select(e => e.FullName));
        foreach (var entry in zip.Entries.Where(e => e.FullName != Home))
        {
            using var content = new MemoryStream();
            await using (var packed = await entry.OpenAsync(Ct))
            {
                await packed.CopyToAsync(content, Ct);
            }

            Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(Source, entry.FullName), Ct), content.ToArray());
        }
    }

    /// <summary>
    /// FR-017: the button knows where it was downloaded. The browser says it best: behind a proxy Winnow may see another address. A website
    /// that leads to the download cannot put its own into it.
    /// </summary>
    [Theory]
    [InlineData("same-origin", "https://winnow.example.com/settings", "https://winnow.example.com")]
    [InlineData("same-origin", "http://winnow.example.com:8080/settings", "http://winnow.example.com:8080")]
    [InlineData("same-origin", null, "http://inside:8080")]
    [InlineData("same-origin", "/settings", "http://inside:8080")]
    [InlineData("cross-site", "https://foreign.example.com/", "http://inside:8080")]
    [InlineData("same-site", "https://foreign.example.com/", "http://inside:8080")]
    [InlineData("none", null, "http://inside:8080")]
    [InlineData(null, "https://foreign.example.com/", "http://inside:8080")]
    public async Task It_has_the_address_that_it_was_downloaded_from(string? site, string? page, string expected)
    {
        using var app = new WinnowAppFactory();
        using var request = new HttpRequestMessage(HttpMethod.Get, Address);
        request.Headers.Host = "inside:8080";
        if (site is not null)
        {
            request.Headers.Add("Sec-Fetch-Site", site);
        }

        if (page is not null)
        {
            request.Headers.TryAddWithoutValidation("Referer", page);
        }

        using var response = await app.CreateBrowser().SendAsync(request, Ct);

        await using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync(Ct));
        await using var home = await zip.GetEntry(Home)!.OpenAsync(Ct);
        Assert.Equal(expected, (await JsonSerializer.DeserializeAsync<JsonElement>(home, cancellationToken: Ct)).GetProperty("address").GetString());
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
