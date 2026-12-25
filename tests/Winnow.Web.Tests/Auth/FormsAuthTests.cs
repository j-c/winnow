using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Winnow.TestSupport;
using Winnow.Web.Auth;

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
    public async Task US5_S4_The_sixth_attempt_within_the_window_gets_the_page_that_says_how_long_to_wait()
    {
        using var app = AuthTestHelpers.FormsApp().WithRemoteIp("192.0.2.10");
        using var client = app.CreateBrowser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(password: "nope")).StatusCode);
        }

        var sixth = await client.LoginAsync(returnUrl: "/items/abc"); // the right password does not help any more

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.Null(sixth.SetCookieFor(AuthTestHelpers.SessionCookie));
        Assert.InRange(sixth.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(15));
        var html = await sixth.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("Too many attempts. Wait 15 minutes, then try again.", html);
        Assert.Contains("value=\"/items/abc\"", html); // after waiting it still leads there
        Assert.DoesNotContain(AuthTestHelpers.Password, html);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/login", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public void The_limit_is_counted_for_each_client_and_signing_in_counts_as_well()
    {
        using var attempts = new LoginAttempts();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Null(attempts.Count("192.0.2.10"));
        }

        Assert.NotNull(attempts.Count("192.0.2.10"));
        Assert.Null(attempts.Count("192.0.2.11"));
        Assert.Equal((5, TimeSpan.FromMinutes(15)), (LoginAttempts.Limit, LoginAttempts.Window));
    }

    [Fact]
    public async Task A_form_without_its_token_is_refused()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();

        var login = await client.PostFormAsync("/login", [new("Username", AuthTestHelpers.Username), new("Password", AuthTestHelpers.Password)], null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        Assert.Null(login.SetCookieFor(AuthTestHelpers.SessionCookie));

        await client.LoginAsync();
        var logout = await client.PostFormAsync("/logout", [], null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, logout.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task US5_S7_Logout_ends_the_session()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        await client.LoginAsync();

        var logout = await client.LogoutAsync();
        var after = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.True(logout.IsRedirectTo("/signed-out"), logout.Headers.Location?.OriginalString);
        Assert.Contains("<h1>Signed out</h1>", await client.GetStringAsync("/signed-out", TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Redirect, after.StatusCode);
        Assert.Contains("/login", after.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Logout_by_get_just_goes_home()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();

        var response = await client.GetAsync("/logout", TestContext.Current.CancellationToken);

        Assert.True(response.IsRedirectTo("/"));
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
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/css/tokens.css", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/login", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Login_post_is_not_available_outside_forms_mode()
    {
        using var app = new WinnowAppFactory();
        using var client = app.CreateBrowser();
        // There is no form to take a token from, so it is made here, as if somebody had kept one from before.
        var tokens = app.Services.GetRequiredService<IAntiforgery>().GetTokens(new DefaultHttpContext { RequestServices = app.Services });
        client.DefaultRequestHeaders.Add("Cookie", $"{app.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.Cookie.Name}={tokens.CookieToken}");

        var response = await client.PostFormAsync("/login", [new("Username", "x"), new("Password", "y")], tokens.RequestToken, TestContext.Current.CancellationToken);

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
