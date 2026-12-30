using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>What the small window says in every other case, and what happens when nobody sees it (008, contracts/browser-button.md).</summary>
public sealed class SmallWindowTests : ButtonTest
{
    private readonly ForeignSite _other = new();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _other.DisposeAsync();
    }

    /// <summary>Starts something at Winnow's address that is not the app of these tests.</summary>
    private async Task<string> StartOtherAsync(Action<WebApplication>? answers = null)
    {
        _other.Answers = answers;
        await _other.StartAsync();
        return $"http://127.0.0.1:{new Uri(_other.Address).Port}";
    }

    private static IResult Session() => Results.Json(new { signedIn = false, csrfToken = (string?)null });

    /// <summary>The browser refuses to open the small window by itself, as when no window of it has the focus.</summary>
    private Task KeepClosedAsync() => InButtonAsync("globalThis.openPopup = chrome.action.openPopup; chrome.action.openPopup = async () => { throw new Error('No window.') }");

    private Task LetOpenAsync() => InButtonAsync("void (chrome.action.openPopup = globalThis.openPopup)");

    private Task ChooseUnseenAsync(string link) =>
        InButtonAsync($"void chrome.contextMenus.onClicked.dispatch({{ menuItemId: 'add', linkUrl: {JsonSerializer.Serialize(link)} }}, {{}})");

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task Before_it_is_set_up_a_press_leads_to_the_set_up_page(string engine)
    {
        _ = engine;
        await StartBrowserAsync(null);
        await VisitAsync(OtherPage);

        var page = await Browser.RunAndWaitForPageAsync(() => InButtonAsync("chrome.action.openPopup()"));

        await Expect(page.GetByLabel("The address of your Winnow")).ToBeFocusedAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/setup\\.html$"));
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task Without_a_session_it_leads_to_the_sign_in(string engine)
    {
        _ = engine;
        App.WithFormsSignIn();
        StartApp();
        await StartBrowserAsync(Address);
        await VisitAsync(VideoPage);

        var window = await PressAsync();

        await ExpectAsync(window, "Not added yet. Sign in to Winnow, and it will be.", "Sign in");
        await ExpectSignInAsync(await OpenFromAsync(window, "Sign in"));
        Assert.Empty(await VideosAsync());
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task Something_else_at_the_address_is_named_and_can_be_opened(string engine)
    {
        _ = engine;
        var address = await StartOtherAsync(app => app.MapFallback(() => Results.Content("<!doctype html><title>Who are you?</title>", "text/html")));
        await StartBrowserAsync(address);
        await VisitAsync(VideoPage);

        var window = await PressAsync();

        await ExpectAsync(window, $"Not added. Something other than Winnow answered at {address}, perhaps a sign-in in front of it.", "Open Winnow");
        await Expect(await OpenFromAsync(window, "Open Winnow")).ToHaveURLAsync($"{address}/add?url={Uri.EscapeDataString(Link)}");
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task An_error_is_told_and_can_be_tried_again(string engine)
    {
        _ = engine;
        var broken = true;
        var address = await StartOtherAsync(app =>
        {
            app.MapGet("/api/v1/session", Session);
            app.MapPost("/api/v1/items", () => broken ? Results.StatusCode(500) : Results.Json(new { duplicate = true, item = new { id = "01OLD" } }));
        });
        await StartBrowserAsync(address);
        await VisitAsync(OtherPage);

        var window = await ChooseAsync(Link);

        await ExpectAsync(window, "Not added. Winnow answered with an error (500).", "Try again");
        broken = false;
        await PressAsync(window, "Try again");
        await ExpectAsync(window, "Already in Winnow.", "Open");
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task When_the_window_stays_closed_the_icon_says_it_and_the_next_press_tells_more(string engine)
    {
        _ = engine;
        StartApp();
        await StartBrowserAsync(Address);
        await VisitAsync(OtherPage);
        await KeepClosedAsync();

        await ChooseUnseenAsync(Link);
        await UntilAsync(async () => await SignAsync() == "✓", "the icon had a sign");
        Assert.Equal("Added to Winnow", (await InButtonAsync("chrome.action.getTitle({})")).GetString());

        await LetOpenAsync();
        var window = await PressAsync();
        await ExpectAsync(window, "Added to Winnow.", "Open");
        await LeaveAsync(window);
        Assert.Equal(string.Empty, await SignAsync());
        Assert.Equal("Add to Winnow", (await InButtonAsync("chrome.action.getTitle({})")).GetString());
        Assert.Equal(1, Asked);

        await ExpectAsync(await PressAsync(), "There is no YouTube video here."); // a press is about the open page again
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task A_window_that_was_open_for_long_can_still_try_again(string engine)
    {
        _ = engine;
        var broken = true;
        var address = await StartOtherAsync(app =>
        {
            app.MapGet("/api/v1/session", Session);
            app.MapPost("/api/v1/items", () => broken ? Results.StatusCode(500) : Results.Json(new { duplicate = true, item = new { id = "01OLD" } }));
        });
        await StartBrowserAsync(address);
        await VisitAsync(OtherPage);
        var window = await ChooseAsync(Link);
        await ExpectAsync(window, "Not added. Winnow answered with an error (500).", "Try again");

        await StopAsync();
        broken = false;
        await PressAsync(window, "Try again");

        await ExpectAsync(window, "Already in Winnow.", "Open");
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task What_nobody_has_seen_is_still_known_after_the_browser_stopped_the_button(string engine)
    {
        _ = engine;
        StartApp();
        await StartBrowserAsync(Address);
        var own = await OpenOwnAsync("setup.html");
        await KeepClosedAsync();
        await ChooseUnseenAsync(Link);
        await UntilAsync(async () => await SignAsync() == "✓", "the icon had a sign");

        await StopAsync();
        await own.BringToFrontAsync();
        await own.EvaluateAsync("chrome.action.openPopup()");

        await ExpectAsync(await SmallWindowAsync(), "Added to Winnow.", "Open");
        await StartedAsync();
        await UntilAsync(async () => await SignAsync() == string.Empty, "the sign had gone");
        Assert.Equal(1, Asked);
    }

    /// <summary>FR-004: a video is not lost without a word, also when the window is closed while Winnow has not answered.</summary>
    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task What_failed_unseen_is_told_after_what_went_well(string engine)
    {
        _ = engine;
        var answer = new TaskCompletionSource();
        var fails = true;
        var address = await StartOtherAsync(app =>
        {
            app.MapGet("/api/v1/session", Session);
            app.MapPost("/api/v1/items", async () =>
            {
                if (!fails)
                {
                    return Results.Json(new { duplicate = false, item = new { id = "01NEW" } }, statusCode: 202);
                }

                await answer.Task;
                return Results.StatusCode(503);
            });
        });
        await StartBrowserAsync(address);
        await VisitAsync(OtherPage);

        var window = await ChooseAsync(Link);
        await ExpectAsync(window, "Adding…");
        await LeaveAsync(window);
        answer.SetResult();
        await UntilAsync(async () => await SignAsync() == "!", "the icon had a sign");
        Assert.Equal("Not added to Winnow. Press to see why", (await InButtonAsync("chrome.action.getTitle({})")).GetString());

        fails = false;
        window = await ChooseAsync("https://youtu.be/" + OtherVideo);
        await ExpectAsync(window, "Added to Winnow.", "Open");
        await LeaveAsync(window);
        await UntilAsync(async () => await SignAsync() == "!", "the older one was still to be told");

        window = await PressAsync();
        await ExpectAsync(window, "Not added. Winnow answered with an error (503).", "Try again");
        await PressAsync(window, "Try again");
        await ExpectAsync(window, "Added to Winnow.", "Open");
        await LeaveAsync(window);
        await UntilAsync(async () => await SignAsync() == string.Empty, "nothing was left to tell");
    }

    [Theory]
    [EveryEngine(ColorScheme.Light, Only = Browsers.Chromium)]
    [EveryEngine(ColorScheme.Dark, Only = Browsers.Chromium)]
    public async Task Its_pages_can_be_used_by_everyone(string engine, ColorScheme scheme)
    {
        _ = engine;
        await StartBrowserAsync("http://127.0.0.1:9", scheme);
        await InButtonAsync("""
            chrome.storage.session.set({ unseen: [{ n: 1, outcome: { state: 'unreachable', address: 'http://127.0.0.1:9', link: 'https://www.youtube.com/watch?v=aqz-KE-bpKQ' } }] })
            """);
        var axe = await File.ReadAllTextAsync(Path.Combine(RepoPaths.Root, "ui", "node_modules", "axe-core", "axe.min.js"), Ct);

        foreach (var file in new[] { "popup.html", "setup.html" })
        {
            var page = await OpenOwnAsync(file);
            await Expect(page.GetByRole(AriaRole.Button).First).ToBeVisibleAsync();
            await page.EvaluateAsync(axe);
            var found = await page.EvaluateAsync<string[]>(
                "async () => (await axe.run(document, { runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'] })).violations.map(v => v.id + ': ' + v.nodes[0].html)");
            Assert.Empty(found);
        }
    }
}
