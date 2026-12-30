using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Winnow.E2E.Tests.Adding;

/// <summary>US3 of 008: the browser button when Winnow asks who the owner is. Without protection: <see cref="US2_ButtonTests"/>.</summary>
public sealed class US3_ButtonTests : ButtonTest
{
    private readonly Protection _protection = new();

    protected override string Through(string address) => _protection.Through(address);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _protection.DisposeAsync();
    }

    private async Task StartAsync(string how, bool blocksOthers = false)
    {
        await _protection.ProtectAsync(App, how);
        StartApp();
        await StartBrowserAsync(Address, blocksOthers: blocksOthers);
    }

    private async Task SignInAtWinnowAsync(string how)
    {
        var own = await VisitAsync(Address);
        await Protection.SignInAsync(own, how);
        await Expect(own.GetByText("Nothing here yet.")).ToBeVisibleAsync();
    }

    /// <summary>FR-021: no password, no session, no token, and none of the videos.</summary>
    private async Task AssertKeepsOnlyTheAddressAsync()
    {
        var kept = (await InButtonAsync("Promise.all(['local', 'sync', 'session'].map(where => chrome.storage[where].get(null))).then(JSON.stringify)")).GetString();
        Assert.Equal($$"""[{"address":"{{Address}}"},{},{"unseen":[]}]""", kept);
    }

    [Theory]
    [EveryEngine(Protection.Form, Only = Browsers.Chromium)]
    [EveryEngine(Protection.Asks, Only = Browsers.Chromium)]
    [EveryEngine(Protection.Knows, Only = Browsers.Chromium)]
    public async Task US3_S1_With_a_session_a_video_is_added_without_a_question(string engine, string how)
    {
        _ = engine;
        await StartAsync(how);
        await SignInAtWinnowAsync(how);
        await VisitAsync(OtherPage);

        var window = await ChooseAsync(Link);

        await ExpectAsync(window, "Added to Winnow.", "Open");
        Assert.Equal([Video], await VideosAsync());
        await LeaveAsync(window);
        await AssertKeepsOnlyTheAddressAsync();
    }

    [Theory]
    [EveryEngine(Protection.Form, Only = Browsers.Chromium)]
    [EveryEngine(Protection.Asks, Only = Browsers.Chromium)]
    [EveryEngine(Protection.Knows, Only = Browsers.Chromium)]
    public async Task US3_S3_Without_a_session_one_press_leads_through_the_sign_in_to_the_added_video(string engine, string how)
    {
        _ = engine;
        await StartAsync(how);
        await VisitAsync(OtherPage);

        var window = await ChooseAsync(Link);
        await ExpectAsync(window, "Not added yet. Sign in to Winnow, and it will be.", "Sign in");
        Assert.Empty(await VideosAsync());
        var page = await OpenFromAsync(window, "Sign in");
        await Protection.SignInAsync(page, how);

        await Expect(Said(page)).ToHaveTextAsync(Added);
        Assert.Equal([Video], await VideosAsync());
        await AssertKeepsOnlyTheAddressAsync();
        await VisitAsync(OtherPage);
        await ExpectAsync(await ChooseAsync($"https://youtu.be/{OtherVideo}"), "Added to Winnow.", "Open"); // it has the session now
    }

    /// <summary>The browser's own rule against being followed must not hit the button: the owner has allowed it to use Winnow.</summary>
    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task With_cookies_of_other_sites_blocked_the_session_still_counts(string engine)
    {
        _ = engine;
        await StartAsync(Protection.Form, blocksOthers: true);
        Assert.Equal("none", await CookieInsideOtherSiteAsync());
        await SignInAtWinnowAsync(Protection.Form);
        await VisitAsync(OtherPage);

        await ExpectAsync(await ChooseAsync(Link), "Added to Winnow.", "Open");

        Assert.Equal([Video], await VideosAsync());
    }

    /// <summary>Shows that the test before this one blocks something.</summary>
    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task Without_that_rule_another_site_gets_its_cookies(string engine)
    {
        _ = engine;
        await StartAsync(Protection.Form);

        Assert.Equal("probe=yes", await CookieInsideOtherSiteAsync());
    }

    /// <summary>What a server at 127.0.0.1, which has set a cookie for use inside other sites, gets back from a page at localhost.</summary>
    private async Task<string> CookieInsideOtherSiteAsync()
    {
        await using var site = new ForeignSite();
        site.Answers = app =>
        {
            app.MapGet("/set", (HttpContext context) => context.Response.Headers.SetCookie = "probe=yes; Path=/; SameSite=None; Secure");
            app.MapGet("/get", (HttpContext context) =>
            {
                context.Response.Headers.AccessControlAllowOrigin = context.Request.Headers.Origin;
                context.Response.Headers.AccessControlAllowCredentials = "true";
                return context.Request.Headers.Cookie is [{ Length: > 0 } cookie] ? cookie : "none";
            });
        };
        await site.StartAsync();
        var other = $"http://127.0.0.1:{new Uri(site.Address).Port}";
        await VisitAsync(other + "/set");
        var page = await VisitAsync(site.Address);
        return await page.EvaluateAsync<string>("address => fetch(address, { credentials: 'include' }).then(answer => answer.text())", other + "/get");
    }
}
