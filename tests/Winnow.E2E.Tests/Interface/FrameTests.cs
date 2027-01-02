using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>The frame that all pages share: which layout a screen gets, what the bar holds, and what an unknown address says (FR-010, FR-015).</summary>
public sealed class FrameTests : InterfaceTest
{
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.PhoneOnItsSide)]
    [EveryEngine(Screens.LargePhone)]
    [EveryEngine(Screens.LargePhoneOnItsSide)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.TabletOnItsSide)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task Every_screen_gets_its_layout(string engine, string screen)
    {
        await SeedAsync();
        var page = await OpenAsync(engine, screen);

        await ShowsLayoutAsync(page, Screens.Named(screen).Layout);
    }

    [Theory]
    [EveryEngine(767, "phone")]
    [EveryEngine(768, "tablet")]
    [EveryEngine(1279, "tablet")]
    [EveryEngine(1280, "desktop")]
    [EveryEngine(2399, "desktop")]
    [EveryEngine(2400, "wide")]
    public async Task On_a_large_screen_the_width_of_the_window_decides_and_a_limit_belongs_to_the_larger_layout(string engine, int width, string layout)
    {
        await SeedAsync();
        var page = await OpenAsync(engine, Screens.Window(width, layout));

        await ShowsLayoutAsync(page, layout);
    }

    [Theory]
    [EveryEngine]
    public async Task The_layout_follows_the_window_without_loading_the_page_again(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(1440, "desktop"));
        await page.EvaluateAsync("window.stillTheSamePage = true");

        foreach (var (width, layout) in new[] { (800, "tablet"), (500, "phone"), (2500, "wide"), (1440, "desktop") })
        {
            await page.SetViewportSizeAsync(width, 900);
            await Expect(page.Locator($"[data-layout={layout}]")).ToHaveCountAsync(1);
        }

        Assert.True(await page.EvaluateAsync<bool>("window.stillTheSamePage"));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task An_unknown_address_says_so_and_leads_to_the_library(string engine, string screen)
    {
        Expected.Add("404"); // the browser reports the status of the page itself
        var page = await OpenAsync(engine, screen, "/nothing/here");

        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("There is no such page");
        await Expect(page).ToHaveTitleAsync("W · There is no such page");
        await page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Link, new() { Name = "library" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(page).ToHaveTitleAsync("Winnow");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task The_bar_leads_to_the_library_and_the_settings_and_offers_no_sign_out_without_protection(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen);
        var bar = page.GetByRole(AriaRole.Banner);

        await bar.GetByRole(AriaRole.Link, new() { Name = "Settings" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + (screen == Screens.Phone ? "/settings" : "/settings/system")); // spec 010
        await Expect(bar.GetByRole(AriaRole.Button, new() { Name = "Sign out" })).ToHaveCountAsync(0);
        await bar.GetByRole(AriaRole.Link, new() { Name = "Winnow" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/");
    }

    /// <summary>Signed in, because the right side of the bar is at its widest then.</summary>
    [Theory]
    [EveryEngine(768, "tablet")]
    [EveryEngine(1280, "desktop")]
    [EveryEngine(2400, "wide")]
    public async Task The_link_field_stands_in_the_middle_of_the_bar_with_its_button_in_it(string engine, int width, string layout)
    {
        Expected.AddRange(["400", "401"]); // the link that is none, and the first visit
        App.WithFormsSignIn();
        await SeedAsync();
        var page = await (await NewContextAsync(engine, Screens.Window(width, layout).Options(engine))).NewPageAsync();
        await page.GotoAsync("/");
        await page.GetByLabel("Username").FillAsync(FormsCopy.Username);
        await page.GetByLabel("Password").FillAsync(FormsCopy.Password);
        await Button(page, "Sign in").ClickAsync();
        await Expect(Button(page, "Sign out")).ToBeVisibleAsync();

        var bar = page.GetByRole(AriaRole.Banner);
        var field = (await bar.GetByLabel("Paste a YouTube link").BoundingBoxAsync())!;
        var button = (await Button(bar, "Get gist").BoundingBoxAsync())!;
        Assert.Equal(width / 2.0, field.X + (field.Width / 2), 1.0);
        Assert.True(field.Width >= 300, $"The field is only {field.Width} px wide.");
        Assert.InRange(button.X, field.X + (field.Width / 2), field.X + field.Width - button.Width);
        Assert.InRange(button.Y, field.Y, field.Y + field.Height - button.Height);

        await bar.GetByLabel("Paste a YouTube link").FillAsync("not a link");
        await Button(bar, "Get gist").ClickAsync();
        await Expect(bar.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
    }

    [Theory]
    [EveryEngine]
    public async Task Without_javascript_a_sentence_says_that_winnow_needs_it(string engine)
    {
        var options = Screens.Named(Screens.Phone).Options(engine);
        options.JavaScriptEnabled = false;
        var context = await NewContextAsync(engine, options);
        var page = await context.NewPageAsync();

        await page.GotoAsync("/");

        // Playwright's queries do not look into noscript, which a browser without scripts shows.
        Assert.Contains("Winnow needs JavaScript.", await page.InnerTextAsync("body"));
    }

    private async Task SeedAsync()
    {
        StartApp();
        await App.SeedDoneItemsAsync(3);
    }

    /// <summary>The page says which layout it has, and its columns are really there.</summary>
    private static async Task ShowsLayoutAsync(IPage page, string layout)
    {
        await Expect(page.Locator("[data-layout]")).ToHaveAttributeAsync("data-layout", layout);
        await page.Locator(".list-column").GetByRole(AriaRole.Link).First.ClickAsync();
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/items/"));

        var isPhone = layout == "phone";
        await Expect(page.Locator(":is(.video-column, .transcript-column):visible")).ToHaveCountAsync(isPhone ? 0 : 2);
        var list = await page.Locator(".list-column").BoundingBoxAsync();
        var gist = (await page.Locator(".gist-column").BoundingBoxAsync())!;
        var video = isPhone ? null : await page.Locator(".video-column").BoundingBoxAsync();
        var transcript = isPhone ? null : await page.Locator(".transcript-column").BoundingBoxAsync();
        var window = page.ViewportSize!;
        switch (layout)
        {
            case "phone":
                Assert.Null(list);
                Assert.Equal(0, gist.X, 1.0);
                Assert.Equal(window.Width, gist.Width, 1.0);
                break;
            case "tablet":
                Assert.Equal(72, list!.Width, 1.0);
                Assert.Equal(video!.Width, gist.Width, 1.5);
                Assert.Equal(video.X, transcript!.X, 1.0);
                Assert.True(transcript.Y >= video.Y + video.Height - 1);
                break;
            case "desktop":
                Assert.Equal(320, list!.Width, 1.0);
                Assert.Equal(320, gist.X, 1.0);
                Assert.Equal(video!.X, transcript!.X, 1.0);
                Assert.True(transcript.Y >= video.Y + video.Height - 1);
                break;
            default:
                Assert.Equal(360, list!.Width, 1.0);
                Assert.InRange(gist.Width, 700, 760);
                Assert.True(video!.X >= gist.X + gist.Width - 1);
                Assert.True(transcript!.X >= video.X + video.Width - 1);
                break;
        }

        Assert.Equal(window.Width, await page.EvaluateAsync<int>("document.documentElement.scrollWidth"));
    }
}
