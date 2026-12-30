using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>
/// US1 of 008: a video shared from a phone. No test tool has Android's share menu, so what the phone sends is sent from a page (see
/// <see cref="AddingTest.ShareAsync"/>). The menu itself is tried by hand (quickstart §1).
/// </summary>
public sealed class US1_PhoneTests : AddingTest
{
    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US1_S1_Chrome_finds_nothing_that_keeps_Winnow_from_being_installed(string engine)
    {
        _ = engine;

        var (description, reasons) = await AskChromiumAsync(Screens.Android);

        Assert.Equal(Address + "/manifest.webmanifest", description.GetProperty("url").GetString());
        Assert.Empty(description.GetProperty("errors").EnumerateArray().Select(e => e.ToString()));
        Assert.Empty(reasons);
    }

    /// <summary>FR-030: installing would add nothing there, so the browser has no sign for it in its address bar either.</summary>
    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task On_a_computer_Chrome_does_not_take_Winnow_for_an_app(string engine)
    {
        _ = engine;

        var (description, reasons) = await AskChromiumAsync(userAgent: null);

        Assert.Equal(string.Empty, description.GetProperty("url").GetString());
        Assert.Equal(["no-manifest"], reasons);
    }

    /// <summary>
    /// What Chromium reads about Winnow as an app, and its reasons against installing it. This needs the whole Chromium: the light one of the
    /// other tests never has a reason, whatever the page is.
    /// </summary>
    private async Task<(JsonElement Description, string?[] Reasons)> AskChromiumAsync(string? userAgent)
    {
        StartApp();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Channel = "chromium", Headless = true });
        var page = await browser.NewPageAsync(new() { UserAgent = userAgent });
        await page.GotoAsync(Address);
        await Expect(page.GetByRole(AriaRole.Banner)).ToBeVisibleAsync();
        var chromium = await page.Context.NewCDPSessionAsync(page);
        var description = (await chromium.SendAsync("Page.getAppManifest"))!.Value;
        var reasons = (await chromium.SendAsync("Page.getInstallabilityErrors"))!.Value.GetProperty("installabilityErrors")
            .EnumerateArray().Select(e => e.GetProperty("errorId").GetString()).Where(id => id != "in-incognito"); // it is a private window
        return (description, [.. reasons]);
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S2_A_shared_video_stands_at_the_top_of_the_library_and_its_gist_is_made(string engine)
    {
        StartApp();
        await App.SeedGistAsync("aaaaaaaaaaa", "Already there", cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Phone);
        await Expect(Rows(page)).ToHaveCountAsync(1);

        await ShareAsync(page, $"https://youtu.be/{Video}?si=tracking", "A shared film");

        await Expect(Said(page)).ToHaveTextAsync(Added);
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(Rows(page).First.GetByRole(AriaRole.Link)).ToHaveTextAsync("A shared film");
        await UntilAsync(async () => (await Api.GetLibraryAsync(Ct))[0].Status == "done", "its gist was there");
        await Rows(page).First.GetByRole(AriaRole.Link).ClickAsync();
        await Expect(Gist(page).GetByText("A gist.")).ToBeVisibleAsync();
        Assert.Equal(["same-origin"], App.Origins);
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S3_A_known_video_opens_its_gist_and_nothing_is_made_again(string engine)
    {
        StartApp();
        var id = await App.SeedGistAsync(Video, "Known", cancellationToken: Ct);
        await App.SeedGistAsync("aaaaaaaaaaa", "A newer one", cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Phone);

        await ShareAsync(page, $"https://youtu.be/{Video}");

        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Known");
        Assert.Empty(App.Captions.Fetched);
    }

    [Theory]
    [EveryEngine("https://www.youtube.com/@somechannel")]
    [EveryEngine("https://www.youtube.com/playlist?list=PLabc123")]
    [EveryEngine("https://example.com/an-article")]
    public async Task US1_S4_Something_without_a_video_is_shown_and_not_added(string engine, string text)
    {
        var page = await OpenAsync(engine, Screens.Phone);

        await ShareAsync(page, text, "Its name");

        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(NoVideo);
        await Expect(Field(page)).ToHaveValueAsync(text);
        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        Assert.Empty(await VideosAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S5_Coming_back_to_the_page_adds_nothing_again_not_even_after_deleting(string engine)
    {
        var page = await OpenAsync(engine, Screens.Phone, "/settings");
        await ShareAsync(page, $"https://youtu.be/{Video}");
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await ExpectLibraryAsync(page);

        await page.ReloadAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Rows(page).GetByRole(AriaRole.Link).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/items/"));
        await page.GoBackAsync();
        await ExpectLibraryAsync(page);

        var id = (await Api.GetLibraryAsync(Ct))[0].Id;
        (await Api.CallAsync(HttpMethod.Delete, $"/items/{id}", cancellationToken: Ct)).EnsureSuccessStatusCode();
        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        await page.GoBackAsync(); // to the page that the video was shared from
        await Expect(page).ToHaveURLAsync(Address + "/settings");
        await page.GoForwardAsync();
        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();

        // A page that is restored is opened with the address that it had.
        var restored = await OpenAsync(page.Context, page.Url);
        await Expect(restored.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        Assert.Single(App.Origins);
        Assert.Empty(await VideosAsync());
    }
}
