using System.Net;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Auth;

public sealed class OidcAuthTests : IAsyncLifetime
{
    private readonly FakeOidcProvider _idp = new();
    private readonly HttpClient _idpBrowser = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });

    public async ValueTask InitializeAsync() => await _idp.StartAsync();

    public async ValueTask DisposeAsync()
    {
        _idpBrowser.Dispose();
        await _idp.DisposeAsync();
    }

    private WinnowAppFactory OidcApp(string claim = "sub", string value = "user-1", string publicBaseUrl = "http://winnow.example.com") =>
        new WinnowAppFactory()
            .WithSetting("Auth:Mode", "oidc")
            .WithSetting("Auth:Oidc:Authority", _idp.Authority)
            .WithSetting("Auth:Oidc:ClientId", FakeOidcProvider.ClientId)
            .WithSetting("Auth:Oidc:ClientSecret", FakeOidcProvider.ClientSecret)
            .WithSetting("Auth:Oidc:AllowedClaim", claim)
            .WithSetting("Auth:Oidc:AllowedValue", value)
            .WithSetting("Winnow:PublicBaseUrl", publicBaseUrl)
            .SyncClockWithBrowser();

    /// <summary>Walks the browser through the provider and back; returns the response to the callback request.</summary>
    private async Task<HttpResponseMessage> SignInAsync(HttpClient browser, string startPath)
    {
        var start = await browser.GetAsync(startPath, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var authorize = await _idpBrowser.GetAsync(start.Headers.Location, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, authorize.StatusCode);
        var callback = authorize.Headers.Location!;
        return await browser.GetAsync(callback.PathAndQuery, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task US5_S5_The_allowed_identity_is_admitted_and_returned_to_the_original_page()
    {
        using var app = OidcApp();
        using var browser = app.CreateBrowser();

        var callback = await SignInAsync(browser, "/Items/abc");

        Assert.True(callback.IsRedirectTo("/Items/abc"), callback.Headers.Location?.OriginalString);
        Assert.NotNull(callback.SetCookieFor(AuthTestHelpers.SessionCookie));
        Assert.Empty(_idp.TokenFailures);
        var home = await browser.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
    }

    [Fact]
    public async Task US5_S6_A_different_identity_sees_access_denied_and_gets_no_session()
    {
        _idp.Claims["sub"] = "someone-else";
        using var app = OidcApp();
        using var browser = app.CreateBrowser();

        var callback = await SignInAsync(browser, "/");
        var denied = await browser.GetAsync("/access-denied", TestContext.Current.CancellationToken);

        Assert.True(callback.IsRedirectTo("/access-denied"));
        Assert.Null(callback.SetCookieFor(AuthTestHelpers.SessionCookie));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var home = await browser.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
    }

    [Fact]
    public async Task Email_mode_admits_a_verified_matching_address()
    {
        using var app = OidcApp("email", "Owner@Example.com");
        using var browser = app.CreateBrowser();

        var callback = await SignInAsync(browser, "/");

        Assert.NotNull(callback.SetCookieFor(AuthTestHelpers.SessionCookie));
    }

    [Fact]
    public async Task Email_mode_refuses_an_unverified_address()
    {
        _idp.Claims["email_verified"] = false;
        using var app = OidcApp("email", "owner@example.com");
        using var browser = app.CreateBrowser();

        var callback = await SignInAsync(browser, "/");

        Assert.True(callback.IsRedirectTo("/access-denied"));
        Assert.Null(callback.SetCookieFor(AuthTestHelpers.SessionCookie));
    }

    [Fact]
    public async Task Email_mode_refuses_a_different_address()
    {
        _idp.Claims["email"] = "other@example.com";
        using var app = OidcApp("email", "owner@example.com");
        using var browser = app.CreateBrowser();

        var callback = await SignInAsync(browser, "/");

        Assert.True(callback.IsRedirectTo("/access-denied"));
    }

    [Fact]
    public async Task US5_S8_The_redirect_uri_comes_from_the_public_base_url_and_pkce_is_used()
    {
        using var app = OidcApp(publicBaseUrl: "https://winnow.example.com/");
        using var browser = app.CreateBrowser();

        var start = await browser.GetAsync("/", TestContext.Current.CancellationToken);
        await _idpBrowser.GetAsync(start.Headers.Location, TestContext.Current.CancellationToken);

        var request = Assert.Single(_idp.AuthorizeRequests);
        Assert.Equal("https://winnow.example.com/signin-oidc", request["redirect_uri"]);
        Assert.Equal("S256", request["code_challenge_method"]);
        Assert.False(string.IsNullOrEmpty(request["code_challenge"]));
        Assert.Equal("code", request["response_type"]);
        Assert.Contains("email", request["scope"]);
    }

    [Fact]
    public async Task An_unreachable_identity_provider_shows_a_clear_error_page()
    {
        using var app = OidcApp();
        app.WithSetting("Auth:Oidc:Authority", "http://127.0.0.1:1");
        using var browser = app.CreateBrowser();

        var start = await browser.GetAsync("/", TestContext.Current.CancellationToken);
        var page = await browser.GetAsync("/auth-error", TestContext.Current.CancellationToken);

        Assert.True(start.IsRedirectTo("/auth-error"), start.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.BadGateway, page.StatusCode);
        Assert.Contains("identity provider", await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_failed_token_exchange_shows_the_error_page()
    {
        using var app = OidcApp();
        using var browser = app.CreateBrowser();
        var start = await browser.GetAsync("/", TestContext.Current.CancellationToken);
        var authorize = await _idpBrowser.GetAsync(start.Headers.Location, TestContext.Current.CancellationToken);
        var callback = authorize.Headers.Location!.PathAndQuery.Replace("code=", "code=forged", StringComparison.Ordinal);

        var response = await browser.GetAsync(callback, TestContext.Current.CancellationToken);

        Assert.True(response.IsRedirectTo("/auth-error"), response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_login_page_starts_the_sign_in_and_logout_ends_the_session()
    {
        using var app = OidcApp();
        using var browser = app.CreateBrowser();
        var start = await browser.GetAsync("/login?returnUrl=%2FItems%2Fz", TestContext.Current.CancellationToken);
        Assert.StartsWith(_idp.Authority + "/authorize", start.Headers.Location!.OriginalString);
        var callback = await SignInAsync(browser, "/login?returnUrl=%2FItems%2Fz");
        Assert.True(callback.IsRedirectTo("/Items/z"));
        var token = await browser.GetTokenAsync("/", TestContext.Current.CancellationToken);

        var logout = await browser.PostFormAsync("/logout", [], token, TestContext.Current.CancellationToken);
        var signedOut = await browser.GetAsync("/signed-out", TestContext.Current.CancellationToken);
        var home = await browser.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal(HttpStatusCode.OK, signedOut.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
    }

    [Fact]
    public async Task Logout_also_ends_the_provider_session_when_it_has_an_end_session_endpoint()
    {
        _idp.AdvertiseEndSession = true;
        using var app = OidcApp();
        using var browser = app.CreateBrowser();
        await SignInAsync(browser, "/");
        var token = await browser.GetTokenAsync("/", TestContext.Current.CancellationToken);

        var logout = await browser.PostFormAsync("/logout", [], token, TestContext.Current.CancellationToken);

        Assert.StartsWith(_idp.Authority + "/end-session", logout.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Healthz_needs_no_session()
    {
        using var app = OidcApp();
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync("/healthz", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
