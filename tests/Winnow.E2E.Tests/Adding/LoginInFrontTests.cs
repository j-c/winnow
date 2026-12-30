using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Adding;

/// <summary>A login of another program stands in front of Winnow, which has none of its own (008, edge cases).</summary>
public sealed class LoginInFrontTests : ButtonTest, IAsyncLifetime
{
    private readonly Gate _gate = new();

    protected override string Through(string address) => _gate.To(address);

    public async ValueTask InitializeAsync() => await _gate.StartAsync();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _gate.DisposeAsync();
    }

    private static async Task GetPastAsync(IPage page)
    {
        await Expect(page).ToHaveTitleAsync(Gate.Title);
        await Button(page, "Let me in").ClickAsync();
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task The_button_says_so_and_the_video_is_waiting_after_that_login(string engine)
    {
        _ = engine;
        await StartBrowserAsync(null);
        await LookForWinnowAtAsync(Address);
        await VisitAsync(OtherPage);

        var window = await ChooseAsync(Link);
        await ExpectAsync(window, $"Not added. Something other than Winnow answered at {Address}, perhaps a sign-in in front of it.", "Open Winnow");
        var page = await OpenFromAsync(window, "Open Winnow");
        await GetPastAsync(page);

        // The browser says now that another website led here, so Winnow asks.
        await Expect(Said(page)).ToHaveTextAsync(WhoSentIt);
        await Expect(Field(page)).ToHaveValueAsync(Link);
        await Button(page, "Get gist").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await VisitAsync(OtherPage);
        await ExpectAsync(await ChooseAsync($"https://youtu.be/{OtherVideo}"), "Added to Winnow.", "Open");
        Assert.Equal([OtherVideo, Video], await VideosAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task What_a_phone_shared_is_lost_there_and_Winnow_says_so(string engine)
    {
        Expected.AddRange(["manifest.webmanifest", "Redirect was not allowed"]); // WebKit asks for the description of the app without cookies
        var context = await NewContextAsync(engine, Screens.Named(Screens.Phone).Options(engine));
        await context.RouteAsync(_gate.Login + "/**", route => route.ContinueAsync());
        await context.RouteAsync(Address + "/phone", route => route.FulfillAsync(new() { ContentType = "text/html", Body = "<title>A phone</title>" }));
        var page = await context.NewPageAsync();
        await page.GotoAsync("/phone");

        await ShareAsync(page, $"https://youtu.be/{Video}");
        await GetPastAsync(page);

        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(NothingArrived);
        Assert.Empty(await VideosAsync());
        await page.GotoAsync("/phone");
        await ShareAsync(page, $"https://youtu.be/{Video}");
        await Expect(Said(page)).ToHaveTextAsync(Added);
        Assert.Equal([Video], await VideosAsync());
    }
}
