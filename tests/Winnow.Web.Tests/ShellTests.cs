using System.Net;
using System.Xml.Linq;
using Microsoft.AspNetCore.Hosting;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests;

/// <summary>
/// The page of the web interface and its files (spec 004, contracts/ui.md, "Addresses" and "Files and headers"): the same page for every
/// address, behind the session, and nothing from other servers. The interface itself is tested in browsers.
/// </summary>
public sealed class ShellTests(ShellTests.Apps apps) : IClassFixture<ShellTests.Apps>
{
    private readonly WinnowAppFactory _app = apps.Open;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> Pages =>
        ["/", "/items/some-id", "/settings", "/settings/system", "/settings/ratings", "/settings/integrations", "/taste/ratings", "/taste/ratings/some-id", "/taste/check"];

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Every_address_answers_with_the_page_of_the_interface(string address)
    {
        using var response = await _app.CreateBrowser().GetAsync(address, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        Assert.Contains("<div id=\"app\">", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task An_unknown_address_gets_the_page_that_says_so_and_a_script_sees_that_it_is_none()
    {
        using var response = await _app.CreateBrowser().GetAsync("/nothing/here", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("<div id=\"app\">", await response.Content.ReadAsStringAsync(Ct));
    }

    [Theory]
    [InlineData("GET", "/events")]
    [InlineData("GET", "/taste")]
    [InlineData("GET", "/taste/export")]
    [InlineData("GET", "/items")]
    [InlineData("GET", "/items/some-id/status")]
    [InlineData("GET", "/items/some-id/transcript")]
    [InlineData("POST", "/")]
    [InlineData("POST", "/items/some-id/rating")]
    [InlineData("POST", "/items/some-id/retry")]
    [InlineData("POST", "/taste")]
    [InlineData("GET", "/js/opened.js")]
    [InlineData("GET", "/js/session.js")]
    [InlineData("GET", "/js/typing.js")]
    [InlineData("GET", "/css/site.css")]
    [InlineData("GET", "/lib/htmx/htmx.min.js")]
    [InlineData("GET", "/index.html")]
    [InlineData("GET", "/assets/index-of-an-older-version.js")]
    [InlineData("GET", "/favicon.ico")]
    public async Task What_the_old_pages_used_and_files_that_do_not_exist_are_not_there(string method, string address)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), address);

        using var response = await _app.CreateBrowser().SendAsync(request, Ct);

        Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, $"{address} answered {(int)response.StatusCode}");
    }

    [Fact]
    public async Task An_unknown_address_of_the_api_is_a_problem_and_no_page()
    {
        using var response = await _app.CreateBrowser().GetAsync("/api/v1/nothing", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_file_with_a_hash_in_its_name_is_kept_and_all_others_are_asked_for_again()
    {
        var browser = _app.CreateBrowser();

        using var hashed = await browser.GetAsync(WinnowAppFactory.StandInScript, Ct);
        using var other = await browser.GetAsync("/css/tokens.css", Ct);

        Assert.Equal("text/javascript", hashed.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TimeSpan.FromDays(365), hashed.Headers.CacheControl?.MaxAge);
        Assert.Contains("immutable", hashed.Headers.CacheControl!.ToString());
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        Assert.Equal("no-cache", other.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task A_missing_file_is_not_kept()
    {
        using var response = await _app.CreateBrowser().GetAsync("/assets/index-missing.js", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null(response.Headers.CacheControl?.MaxAge);
    }

    [Fact]
    public async Task A_page_that_has_not_changed_is_not_sent_again()
    {
        var browser = _app.CreateBrowser();
        using var first = await browser.GetAsync("/", Ct);
        using var again = new HttpRequestMessage(HttpMethod.Get, "/settings");
        again.Headers.IfNoneMatch.Add(first.Headers.ETag!);

        using var second = await browser.SendAsync(again, Ct);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task A_copy_whose_interface_was_not_built_says_so()
    {
        var empty = Directory.CreateTempSubdirectory("winnow-no-interface-");
        try
        {
            using var app = new WinnowAppFactory();
            using var without = app.WithWebHostBuilder(builder => builder.UseWebRoot(empty.FullName));
            using var response = await without.CreateClient().GetAsync("/", Ct);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Contains("scripts/build-ui.sh", await response.Content.ReadAsStringAsync(Ct));
        }
        finally
        {
            empty.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Without_a_session_every_address_leads_to_the_sign_in_and_back()
    {
        var browser = apps.WithSignIn.CreateBrowser();

        foreach (var address in new[] { "/", "/items/some-id", "/taste/check", "/nothing/here", "/index.html" })
        {
            using var response = await browser.GetAsync(address, Ct);

            Assert.True(response.IsRedirectTo("/login?returnUrl=" + Uri.EscapeDataString(address)), $"{address}: {response.StatusCode} {response.Headers.Location}");
            Assert.DoesNotContain("id=\"app\"", await response.Content.ReadAsStringAsync(Ct));
        }

        using var signedIn = await browser.LoginAsync("/items/some-id");
        Assert.True(signedIn.IsRedirectTo("/items/some-id"));
        using var page = await browser.GetAsync("/items/some-id", Ct);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
    }

    [Fact]
    public async Task Without_a_session_the_files_that_the_sign_in_needs_are_there()
    {
        var browser = apps.WithSignIn.CreateBrowser();

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/css/tokens.css", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/css/base.css", Ct)).StatusCode);
        using var icon = await browser.GetAsync("/favicon.svg", Ct);
        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.Equal("image/svg+xml", icon.Content.Headers.ContentType?.MediaType);
        Assert.Equal("svg", XDocument.Parse(await icon.Content.ReadAsStringAsync(Ct)).Root?.Name.LocalName); // browsers show nothing if it is not valid XML
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/assets/index-missing.js", Ct)).StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/nothing/here")]
    [InlineData("/login")]
    [InlineData("/signed-out")]
    [InlineData("/access-denied")]
    [InlineData("/auth-error")]
    public async Task Every_page_may_only_use_winnow_itself_and_pictures_and_the_player_from_youtube(string address)
    {
        var browser = apps.WithSignIn.CreateBrowser();
        if (address is "/" or "/nothing/here")
        {
            using var _ = await browser.LoginAsync();
        }

        using var response = await browser.GetAsync(address, Ct);
        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        var rules = policy.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(r => r.Split(' ', 2)).ToDictionary(r => r[0], r => r[1]);

        Assert.Equal("'self'", rules["default-src"]);
        Assert.Equal("'self' https://*.ytimg.com", rules["img-src"]);
        Assert.Equal("https://www.youtube-nocookie.com", rules["frame-src"]);
        Assert.Equal("'self'", rules["frame-ancestors"]);
        Assert.Equal("'none'", rules["object-src"]);
        Assert.Equal("'none'", rules["base-uri"]);
        Assert.DoesNotContain("form-action", rules.Keys); // it would stop a provider's sign-out
        Assert.DoesNotContain("unsafe", policy);
        Assert.Equal(["default-src", "img-src", "frame-src", "object-src", "base-uri", "frame-ancestors"], rules.Keys); // scripts, styles and connections as in the first
    }

    [Theory]
    [InlineData("/login")]
    [InlineData("/signed-out")]
    public async Task The_pages_of_the_server_need_no_script(string address)
    {
        var html = await apps.WithSignIn.CreateBrowser().GetStringAsync(address, Ct);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("href=\"/css/tokens.css\"", html);
        Assert.Contains("href=\"/css/base.css\"", html);
        Assert.Contains("rel=\"icon\" href=\"/favicon.svg\"", html);
    }

    [Fact]
    public async Task Without_javascript_a_sentence_says_that_winnow_needs_it()
    {
        var html = await _app.CreateBrowser().GetStringAsync("/", Ct);

        Assert.Contains("<noscript>Winnow needs JavaScript.", html);
    }

    /// <summary>Nothing here changes data, so all tests share two apps: one without protection and one with.</summary>
    public sealed class Apps : IDisposable
    {
        public WinnowAppFactory Open { get; } = new();

        public WinnowAppFactory WithSignIn { get; } = AuthTestHelpers.FormsApp();

        public void Dispose()
        {
            Open.Dispose();
            WithSignIn.Dispose();
        }
    }
}
