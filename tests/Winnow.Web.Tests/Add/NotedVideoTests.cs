using System.Net;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;
using static Winnow.Web.Tests.Add.AddTestHelpers;

namespace Winnow.Web.Tests.Add;

/// <summary>
/// <c>/add</c> on copies with a sign-in (008, contracts/adding.md, "What happens", and data-model.md, "Noted video"). What browsers say
/// about the origin after each kind of sign-in is in research R2.
/// </summary>
public sealed class NotedVideoTests : IAsyncLifetime
{
    private const string Note = "winnow.add";
    private const string SecureNote = "__Host-winnow.add";
    private readonly FakeOidcProvider _provider = new();
    private readonly HttpClient _elsewhere = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _provider.StartAsync();

    public async ValueTask DisposeAsync()
    {
        _elsewhere.Dispose();
        await _provider.DisposeAsync();
    }

    private WinnowAppFactory Copy(string mode) =>
        mode == "forms" ? AuthTestHelpers.FormsApp() : new WinnowAppFactory().WithProvider(_provider, "http://winnow.example.com");

    /// <summary>Signs in from where <c>/add</c> led, and says where that leads.</summary>
    private async Task<string> SignInAsync(HttpClient browser, string mode, HttpResponseMessage answer)
    {
        var start = answer.Headers.Location!.OriginalString;
        Assert.StartsWith("/login?returnUrl=", start);
        if (mode == "forms")
        {
            using var signedIn = await browser.LoginAsync(answer.AfterSignIn());
            return signedIn.Headers.Location!.OriginalString;
        }

        using var leaving = await browser.GetAsync(start, Ct);
        using var provider = await _elsewhere.GetAsync(leaving.Headers.Location, Ct);
        using var back = await browser.GetAsync(provider.Headers.Location!.PathAndQuery, Ct);
        return back.Headers.Location!.OriginalString;
    }

    [Theory]
    [InlineData("forms", "same-origin")]
    [InlineData("oidc", "cross-site")] // the provider asked something
    [InlineData("oidc", "none")] // the provider knew the owner
    public async Task Shared_without_a_session_a_video_is_added_after_the_sign_in_and_only_once(string mode, string siteAfterwards)
    {
        using var app = Copy(mode);
        using var browser = app.CreateBrowser();

        using var answer = await browser.ShareAsync($"A film https://youtu.be/{Video}?si=tracking");
        Assert.Equal($"/login?returnUrl=/add?url={Link}", Uri.UnescapeDataString(answer.LeadsTo()));
        Assert.Empty(await app.VideosAsync());

        var back = await SignInAsync(browser, mode, answer);
        using var added = await browser.OpenAsync(back, siteAfterwards);
        Assert.StartsWith("/?added=", added.LeadsTo());
        Assert.Equal([Video], await app.VideosAsync());

        // The note has served. The same address again, for example from a website, is nothing special any more.
        Assert.Contains("expires=Thu, 01 Jan 1970", added.SetCookieFor(Note));
        using var again = await browser.OpenAsync(back, "cross-site");
        Assert.Equal("/?ask=" + Link, again.LeadsTo());
    }

    [Theory]
    [InlineData("forms")]
    [InlineData("oidc")]
    public async Task With_a_session_a_shared_video_is_added_at_once(string mode)
    {
        using var app = Copy(mode);
        using var browser = app.CreateBrowser();
        using var first = await browser.ShareAsync($"https://youtu.be/{Video}");
        await SignInAsync(browser, mode, first);

        using var answer = await browser.ShareAsync($"https://youtu.be/{Other}");

        Assert.StartsWith("/?added=", answer.LeadsTo());
        Assert.Equal([Other], await app.VideosAsync());
    }

    [Theory]
    [InlineData("forms", "POST", "cross-site")]
    [InlineData("forms", "GET", "cross-site")]
    [InlineData("forms", "GET", "same-origin")]
    [InlineData("oidc", "GET", "cross-site")]
    [InlineData("oidc", "GET", "same-site")]
    [InlineData("oidc", "GET", null)]
    public async Task What_a_website_sends_is_not_added_after_a_sign_in_either(string mode, string method, string? site)
    {
        using var app = Copy(mode);
        using var browser = app.CreateBrowser();

        using var answer = method == "GET"
            ? await browser.OpenAsync($"/add?url=https://youtu.be/{Video}", site)
            : await browser.ShareAsync($"https://youtu.be/{Video}", site);
        Assert.Equal("/?ask=" + Link, answer.LeadsTo());
        Assert.False(answer.Headers.Contains("Set-Cookie"));

        // That page needs the sign-in like every other, and comes back to what it was.
        using var page = await browser.OpenAsync(answer.Headers.Location!.OriginalString, site);
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Empty(await app.VideosAsync());
    }

    /// <summary>A website can also lead to the sign-in itself, with an address of its choice to go to afterwards.</summary>
    [Fact]
    public async Task An_address_for_after_the_sign_in_that_a_website_chose_adds_nothing()
    {
        using var app = Copy("forms");
        using var browser = app.CreateBrowser();

        using var signedIn = await browser.LoginAsync($"/add?url=https://youtu.be/{Video}");
        using var answer = await browser.OpenAsync(signedIn.Headers.Location!.OriginalString, "same-origin");

        Assert.Equal("/?ask=" + Link, answer.LeadsTo());
        Assert.Empty(await app.VideosAsync());
    }

    [Fact]
    public async Task Of_two_videos_shared_without_a_session_the_last_one_is_added_and_the_first_one_asked_about()
    {
        using var app = Copy("forms");
        using var browser = app.CreateBrowser();
        using var first = await browser.ShareAsync($"https://youtu.be/{Video}");
        using var second = await browser.ShareAsync($"https://youtu.be/{Other}");

        var back = await SignInAsync(browser, "forms", second);
        using var added = await browser.OpenAsync(back, "same-origin");
        using var asked = await browser.OpenAsync(first.AfterSignIn(), "same-origin");

        Assert.StartsWith("/?added=", added.LeadsTo());
        Assert.Equal("/?ask=" + Link, asked.LeadsTo());
        Assert.Equal([Other], await app.VideosAsync());
    }

    [Fact]
    public async Task A_note_for_another_video_helps_nobody_and_is_gone()
    {
        using var app = Copy("forms");
        using var browser = app.CreateBrowser();
        using var shared = await browser.ShareAsync($"https://youtu.be/{Video}");
        await SignInAsync(browser, "forms", shared);

        using var foreign = await browser.OpenAsync($"/add?url=https://youtu.be/{Other}", "cross-site");
        using var late = await browser.OpenAsync(shared.AfterSignIn(), "cross-site");

        Assert.Equal($"/?ask=https://www.youtube.com/watch?v={Other}", foreign.LeadsTo());
        Assert.NotNull(foreign.SetCookieFor(Note));
        Assert.Equal("/?ask=" + Link, late.LeadsTo());
        Assert.Empty(await app.VideosAsync());
    }

    [Fact]
    public async Task Over_plain_HTTP_the_note_is_kept_for_15_minutes_and_scripts_cannot_read_it()
    {
        using var app = Copy("forms");
        using var browser = app.CreateBrowser();

        using var answer = await browser.ShareAsync($"https://youtu.be/{Video}");

        Assert.Equal($"{Note}={Video}; max-age=900; path=/; samesite=lax; httponly", answer.SetCookieFor(Note));
    }

    [Fact]
    public async Task At_a_secure_address_only_Winnow_itself_can_set_the_note()
    {
        using var app = AuthTestHelpers.FormsApp("https://winnow.example.com");
        using var browser = app.CreateSecureBrowser();

        using var answer = await browser.ShareAsync($"https://youtu.be/{Video}");
        Assert.Equal($"{SecureNote}={Video}; max-age=900; path=/; secure; samesite=lax; httponly", answer.SetCookieFor(SecureNote));

        var back = await SignInAsync(browser, "forms", answer);
        using var added = await browser.OpenAsync(back, "same-origin");
        Assert.StartsWith("/?added=", added.LeadsTo());
        Assert.Contains("secure", added.SetCookieFor(SecureNote)); // or else the browser would not delete it
    }

    [Fact]
    public async Task Somebody_the_provider_knows_but_Winnow_does_not_adds_nothing()
    {
        _provider.Claims["sub"] = "someone-else";
        using var app = Copy("oidc");
        using var browser = app.CreateBrowser();
        using var answer = await browser.ShareAsync($"https://youtu.be/{Video}");

        Assert.Equal("/access-denied", await SignInAsync(browser, "oidc", answer));
        using var again = await browser.OpenAsync(answer.AfterSignIn(), "cross-site");

        Assert.StartsWith("/login?returnUrl=", again.LeadsTo());
        Assert.Empty(await app.VideosAsync());
    }

    [Fact]
    public async Task Without_a_session_something_without_a_video_is_not_shown_before_the_sign_in()
    {
        using var app = Copy("forms");
        using var browser = app.CreateBrowser();

        using var answer = await browser.ShareAsync("only words");
        using var page = await browser.OpenAsync(answer.Headers.Location!.OriginalString, "same-origin");

        Assert.Equal("/?novideo=only words", answer.LeadsTo());
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
    }
}
