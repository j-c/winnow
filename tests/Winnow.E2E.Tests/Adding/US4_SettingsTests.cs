using System.IO.Compression;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>US4 of 008: "Adding videos" in the settings, with the download of the button, and the only offer to install Winnow.</summary>
public sealed class US4_SettingsTests : ButtonTest
{
    private const string WhyOnAPhone = "so you can send a video to Winnow straight from the YouTube app";
    private const string NotSecure = "You opened Winnow at an address that is not secure.";

    private static ILocator Adding(IPage page) => page.Locator(".adding");

    private static ILocator Install(IPage page) => Button(page, "Install Winnow");

    private async Task<IPage> OpenOnAndroidAsync(string engine, string path = "/settings", string? before = null)
    {
        var options = Screens.Named(Screens.Phone).Options(engine);
        options.UserAgent = Screens.Android;
        var context = await NewContextAsync(engine, options);
        if (before is not null)
        {
            await context.AddInitScriptAsync(before);
        }

        return await OpenAsync(context, path);
    }

    private static Task<int> PromptedAsync(IPage page) => page.EvaluateAsync<int>("window.prompted ?? 0");

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US4_S5_The_settings_say_how_on_a_computer_and_on_a_phone(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen, "/settings");

        await Expect(Adding(page).GetByRole(AriaRole.Heading)).ToHaveTextAsync(["Adding videos", "On a computer", "On an Android phone"]);
        await Expect(Adding(page)).ToContainTextAsync("edge://extensions");
        await Expect(Adding(page)).ToContainTextAsync("chrome://extensions");
        await Expect(Adding(page).Locator(".own-address")).ToHaveTextAsync(Address);
        await Expect(Adding(page)).ToContainTextAsync(WhyOnAPhone);
        await Expect(Adding(page)).Not.ToContainTextAsync(NotSecure);
        await Expect(Install(page)).ToHaveCountAsync(0);
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task The_address_is_copied(string engine)
    {
        StartApp();
        var options = Screens.Named(Screens.Laptop).Options(engine);
        if (engine == Browsers.Chromium)
        {
            options.Permissions = ["clipboard-read", "clipboard-write"];
        }

        var page = await OpenAsync(await NewContextAsync(engine, options), "/settings");

        await Button(page, "Copy").ClickAsync();

        await Expect(Button(page, "Copied")).ToBeVisibleAsync();
        await Expect(Messages(page)).ToHaveTextAsync("Copied.");
        if (engine == Browsers.Chromium)
        {
            Assert.Equal(Address, await page.EvaluateAsync<string>("navigator.clipboard.readText()"));
        }
    }

    [Theory]
    [EveryEngine]
    public async Task An_address_that_cannot_be_copied_is_marked(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/settings");
        await page.EvaluateAsync("void (navigator.clipboard.writeText = async () => { throw new Error('Not allowed.') })");

        await Button(page, "Copy").ClickAsync();

        await Expect(Adding(page).GetByRole(AriaRole.Alert)).ToContainTextAsync("The address is marked, so that you can copy it.");
        Assert.Equal(Address, await page.EvaluateAsync<string>("getSelection().toString().trim()"));
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S5_The_button_is_downloaded(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/settings");

        var download = await page.RunAndWaitForDownloadAsync(() => Button(page, "Download the button").ClickAsync());

        Assert.Equal("add-to-winnow.zip", download.SuggestedFilename);
        await using var zip = await ZipFile.OpenReadAsync((await download.PathAsync())!, Ct);
        Assert.Contains("manifest.json", zip.Entries.Select(e => e.FullName));
        await Expect(page).ToHaveURLAsync(Address + "/settings");
    }

    [Theory]
    [EveryEngine]
    public async Task Without_a_connection_the_download_says_so_and_can_be_tried_again(string engine)
    {
        Expected.AddRange(["Failed to load", "ERR_FAILED", "NetworkError", "due to access control checks"]);
        var page = await OpenAsync(engine, Screens.Laptop, "/settings");
        await Expect(Button(page, "Export")).ToBeVisibleAsync();
        await page.RouteAsync("**/api/v1/session", route => route.AbortAsync());

        await Button(page, "Download the button").ClickAsync();

        await Expect(Adding(page).GetByRole(AriaRole.Alert)).ToContainTextAsync("Nothing was downloaded.");
        await page.UnrouteAsync("**/api/v1/session");
        var download = await page.RunAndWaitForDownloadAsync(() => Button(page, "Try again").ClickAsync());
        Assert.Equal("add-to-winnow.zip", download.SuggestedFilename);
        await Expect(Button(page, "Download the button")).ToBeVisibleAsync();
    }

    [Theory]
    [EveryEngine]
    public async Task The_download_of_an_ended_session_leads_to_the_sign_in(string engine)
    {
        var page = await OpenSettingsOfEndedSessionAsync(engine);

        await Button(page, "Download the button").ClickAsync();

        await ExpectSignInAsync(page);
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US4_S5_What_was_downloaded_adds_a_video(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/settings");
        var download = await page.RunAndWaitForDownloadAsync(() => Button(page, "Download the button").ClickAsync());
        var unpacked = Directory.CreateTempSubdirectory("winnow-unpacked-");
        try
        {
            await ZipFile.ExtractToDirectoryAsync((await download.PathAsync())!, unpacked.FullName, Ct);
            await StartBrowserAsync(await Adding(page).Locator(".own-address").InnerTextAsync(), source: unpacked.FullName);
            await VisitAsync(OtherPage);

            await ExpectAsync(await ChooseAsync(Link), "Added to Winnow.", "Open");

            Assert.Equal([Video], await VideosAsync());
        }
        finally
        {
            unpacked.Delete(recursive: true);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S7_Without_a_secure_address_it_says_what_is_missing(string engine)
    {
        var page = await OpenOnAndroidAsync(engine, before: "Object.defineProperty(window, 'isSecureContext', { value: false })");

        await Expect(Adding(page)).ToContainTextAsync(NotSecure);
        await Expect(Install(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S8_No_page_lets_the_browser_offer_the_installation(string engine)
    {
        StartApp();
        var id = await App.SeedGistAsync(Video, "Known", cancellationToken: Ct);
        var page = await OpenOnAndroidAsync(engine, "/");

        foreach (var path in new[] { "/", "/items/" + id, "/taste/check", "/nothing/here", "/settings" })
        {
            Expected.Add("404");
            await page.GotoAsync(path);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeAttachedAsync();
            Assert.True(await OfferInstallingAsync(page), path);
            await Expect(Install(page)).ToHaveCountAsync(path == "/settings" ? 1 : 0);
        }

        Assert.Equal(0, await PromptedAsync(page));
    }

    [Theory]
    [EveryEngine("accepted", "Your browser installs Winnow now.")]
    [EveryEngine("dismissed", "Winnow was not installed.")]
    public async Task US4_S8_The_browser_asks_when_the_button_is_pressed(string engine, string outcome, string words)
    {
        var page = await OpenOnAndroidAsync(engine, "/");
        await OfferInstallingAsync(page, outcome); // on another page, before the settings were opened
        await page.GetByRole(AriaRole.Link, new() { Name = "Settings" }).ClickAsync();
        await Expect(Adding(page)).ToContainTextAsync(WhyOnAPhone);

        await Install(page).ClickAsync();

        await Expect(Adding(page).GetByText(words)).ToBeFocusedAsync();
        await Expect(Install(page)).ToHaveCountAsync(0);
        Assert.Equal(1, await PromptedAsync(page));
        await OfferInstallingAsync(page);
        await Expect(Install(page)).ToBeVisibleAsync();
        await Expect(Adding(page).GetByText(words)).ToHaveCountAsync(0);
    }

    /// <summary>The owner's wish: it would add nothing there, because there is no share menu.</summary>
    [Theory]
    [EveryEngine]
    public async Task On_a_computer_nothing_offers_to_install_Winnow(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/settings");

        Assert.True(await OfferInstallingAsync(page));

        await Expect(Adding(page).GetByRole(AriaRole.Heading)).ToHaveTextAsync(["Adding videos", "On a computer", "On an Android phone"]);
        await Expect(Install(page)).ToHaveCountAsync(0);
        Assert.Equal(0, await PromptedAsync(page));
    }
}
