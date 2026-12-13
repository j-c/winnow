using System.Net;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Auth;

public sealed class FormsAuthTests
{
    [Fact]
    public async Task US5_S3_An_unauthenticated_page_redirects_to_login_and_back_after_signing_in()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();

        var first = await client.GetAsync("/Items/abc?x=1", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.EndsWith("/login?returnUrl=%2FItems%2Fabc%3Fx%3D1", first.Headers.Location!.OriginalString);

        var login = await client.LoginAsync("/Items/abc?x=1");

        Assert.True(login.IsRedirectTo("/Items/abc?x=1"), login.Headers.Location?.OriginalString);
        Assert.NotNull(login.SetCookieFor(AuthTestHelpers.SessionCookie));
        var page = await client.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
    }

    [Fact]
    public async Task Login_ignores_a_return_url_that_leaves_the_site()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();

        var login = await client.LoginAsync("https://evil.example.org/");

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/", login.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("wrong", AuthTestHelpers.Password)]
    [InlineData(AuthTestHelpers.Username, "wrong")]
    public async Task A_bad_username_or_password_gets_the_same_generic_error(string username, string password)
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();

        var response = await client.LoginAsync(username: username, password: password);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Incorrect username or password.", html);
        Assert.Null(response.SetCookieFor(AuthTestHelpers.SessionCookie));
    }

    [Fact]
    public async Task US5_S4_The_sixth_attempt_within_the_window_is_throttled()
    {
        using var app = AuthTestHelpers.FormsApp().WithRemoteIp("192.0.2.10");
        using var client = app.CreateBrowser();
        var token = await client.GetTokenAsync("/login", TestContext.Current.CancellationToken);

        List<HttpStatusCode> codes = [];
        for (var attempt = 0; attempt < 6; attempt++)
        {
            var response = await client.PostFormAsync("/login", [new("Username", "owner"), new("Password", "nope")], token, TestContext.Current.CancellationToken);
            codes.Add(response.StatusCode);
        }

        Assert.All(codes.Take(5), c => Assert.Equal(HttpStatusCode.OK, c));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[5]);
    }

    [Fact]
    public async Task US5_S7_Logout_ends_the_session()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        await client.LoginAsync();
        var token = await client.GetTokenAsync("/", TestContext.Current.CancellationToken);

        var logout = await client.PostFormAsync("/logout", [], token, TestContext.Current.CancellationToken);
        var after = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.True(logout.IsRedirectTo("/login"));
        Assert.Equal(HttpStatusCode.Redirect, after.StatusCode);
        Assert.Contains("/login", after.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_signed_in_page_offers_sign_out()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        await client.LoginAsync();

        var html = await client.GetStringAsync("/", TestContext.Current.CancellationToken);

        Assert.Contains("Sign out", html);
    }

    [Fact]
    public async Task Logout_by_get_just_goes_home()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();

        var response = await client.GetAsync("/logout", TestContext.Current.CancellationToken);

        Assert.True(response.IsRedirectTo("/"));
    }

    [Fact]
    public async Task An_unauthenticated_htmx_request_gets_401_with_a_redirect_to_login()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Items/abc/status");
        request.Headers.Add("HX-Request", "true");
        request.Headers.Add("HX-Current-URL", "http://localhost/Items/abc");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("/login?returnUrl=%2FItems%2Fabc", response.Headers.GetValues("HX-Redirect").Single());
    }

    [Fact]
    public async Task An_htmx_request_without_a_current_url_returns_to_the_requested_path()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Items/abc/status");
        request.Headers.Add("HX-Request", "true");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("/login?returnUrl=%2FItems%2Fabc%2Fstatus", response.Headers.GetValues("HX-Redirect").Single());
    }

    [Fact]
    public async Task The_event_stream_requires_a_session()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();

        var response = await client.GetAsync("/events", HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Location"));
    }

    [Fact]
    public async Task A_post_without_an_antiforgery_token_is_rejected()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        await client.LoginAsync();

        var response = await client.PostAsync("/items", new FormUrlEncodedContent([new("Link", "https://youtu.be/dQw4w9WgXcQ")]), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_layout_carries_the_token_for_htmx()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        await client.LoginAsync();

        var html = await client.GetStringAsync("/", TestContext.Current.CancellationToken);

        Assert.Contains("hx-headers='{\"RequestVerificationToken\":", html);
        Assert.Contains("name=\"csrf-token\"", html);
    }

    [Theory]
    [InlineData("http://winnow.example.com", false)]
    [InlineData("https://winnow.example.com", true)]
    public async Task US5_S9_FR032_The_cookie_is_secure_only_when_the_public_url_is_https(string publicBaseUrl, bool secure)
    {
        using var app = AuthTestHelpers.FormsApp(publicBaseUrl);
        using var client = app.CreateBrowser();

        var login = await client.LoginAsync();
        var cookie = login.SetCookieFor(AuthTestHelpers.SessionCookie)!;

        Assert.Equal(secure, cookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_session_is_sliding_and_lasts_as_long_as_configured()
    {
        using var app = AuthTestHelpers.FormsApp().WithSetting("Auth:SessionLifetime", "2.00:00:00");

        var cookie = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);

        Assert.True(cookie.SlidingExpiration);
        Assert.Equal(TimeSpan.FromDays(2), cookie.ExpireTimeSpan);
    }

    [Fact]
    public async Task The_health_check_and_static_files_need_no_session()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/healthz", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/css/site.css", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/login", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Login_post_is_not_available_outside_forms_mode()
    {
        using var app = new WinnowAppFactory();
        using var client = app.CreateBrowser();
        var token = await client.GetTokenAsync("/", TestContext.Current.CancellationToken);

        var response = await client.PostFormAsync("/login", [new("Username", "x"), new("Password", "y")], token, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True((await client.GetAsync("/login", TestContext.Current.CancellationToken)).IsRedirectTo("/"));
    }

    [Fact]
    public async Task Signing_in_again_while_signed_in_goes_to_the_return_url()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        await client.LoginAsync();

        var response = await client.GetAsync("/login?returnUrl=%2FItems%2Fx", TestContext.Current.CancellationToken);

        Assert.True(response.IsRedirectTo("/Items/x"));
    }
}
