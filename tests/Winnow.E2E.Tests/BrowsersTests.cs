using Microsoft.Playwright;

namespace Winnow.E2E.Tests;

/// <summary>The settings that every browser test relies on.</summary>
public sealed class BrowsersTests
{
    [Fact]
    public void All_three_engines_run_unless_the_setting_names_fewer()
    {
        Assert.Equal(["chromium", "firefox", "webkit"], Browsers.Choose(null));
        Assert.Equal(["chromium", "firefox", "webkit"], Browsers.Choose(" "));
        Assert.Equal(["webkit", "chromium"], Browsers.Choose("webkit, chromium"));
        Assert.Throws<InvalidOperationException>(() => Browsers.Choose("chrome"));
    }

    [Fact]
    public void A_test_for_one_engine_runs_in_it_and_says_so_where_it_was_not_chosen()
    {
        var chromiumOnly = new EveryEngineAttribute(Screens.Phone) { Only = Browsers.Chromium };

        var row = Assert.Single(chromiumOnly.RowsFor(["chromium", "firefox", "webkit"]));
        Assert.Equal(["chromium", Screens.Phone], row.GetData());
        Assert.Null(row.Skip);
        Assert.Equal("Runs only in chromium, which was not chosen.", Assert.Single(chromiumOnly.RowsFor(["firefox"])).Skip);
        Assert.Equal(["chromium", "webkit"], new EveryEngineAttribute().RowsFor(["chromium", "webkit"]).Select(r => r.GetData()[0]));
    }

    [Theory]
    [Trait("Category", "Playwright")]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.LargePhoneOnItsSide)]
    [EveryEngine(Screens.TabletOnItsSide)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task A_page_sees_the_size_of_its_window_and_screen(string engine, string screen)
    {
        await using var host = await PlaywrightHost.StartAsync(engine);
        var wanted = Screens.Named(screen);
        await using var context = await host.Browser.NewContextAsync(wanted.Options(engine, ColorScheme.Dark));
        var page = await context.NewPageAsync();
        await page.SetContentAsync("<meta name=viewport content='width=device-width'><button onclick='this.textContent = `pressed`'>a button</button>");

        Assert.Equal(engine, host.Browser.BrowserType.Name);
        Assert.Equal(
            [wanted.Width, wanted.Height, wanted.Width, wanted.Height],
            await page.EvaluateAsync<int[]>("[window.innerWidth, window.innerHeight, screen.width, screen.height]"));
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(prefers-color-scheme: dark)').matches"));

        // What a page is told about touch differs from engine to engine, so nothing may depend on it. Tapping has to work.
        var button = page.GetByRole(AriaRole.Button);
        await (wanted.Touch ? button.TapAsync() : button.ClickAsync());
        Assert.Equal("pressed", await button.TextContentAsync());
    }
}
