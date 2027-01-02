using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Adding;

/// <summary>What the library says about a video that was sent to Winnow from elsewhere (008, contracts/adding.md, "In the library").</summary>
public sealed class ArrivingTests : AddingTest
{
    private static async Task ExpectNoButtonHasTheFocusAsync(IPage page) =>
        Assert.NotEqual("BUTTON", await page.EvaluateAsync<string>("document.activeElement.tagName"));

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task An_added_video_is_said_to_be_until_the_next_press(string engine, string screen)
    {
        using var captions = new ManualResetEventSlim(false); // that its gist is done would be said too
        App.Captions.For(Video, () =>
        {
            captions.Wait(TimeSpan.FromSeconds(30), CancellationToken.None);
            return Captions("A shared film");
        });
        var page = await OpenAsync(engine, screen);

        await ShareAsync(page, $"A film https://youtu.be/{Video}");

        await Expect(Said(page)).ToHaveTextAsync(Added);
        await Expect(Messages(page)).ToHaveTextAsync(Added);
        captions.Set();
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Expect(Field(page)).ToHaveValueAsync(string.Empty);
        await Expect(Field(page)).ToHaveAttributeAsync("aria-invalid", "false");
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await ExpectLibraryAsync(page);
        await ExpectNoButtonHasTheFocusAsync(page);
        await AssertNoSidewaysScrollingAsync(page);

        await Rows(page).GetByRole(AriaRole.Link).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/items/"));
        await Expect(Said(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task A_link_from_nobody_knows_whom_waits_in_the_field(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen, "/?ask=" + Uri.EscapeDataString(Link));

        await Expect(Said(page)).ToHaveTextAsync(WhoSentIt);
        await Expect(Messages(page)).ToHaveTextAsync(WhoSentIt);
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Expect(Field(page)).ToHaveValueAsync(Link);
        await Expect(Field(page)).ToHaveAccessibleDescriptionAsync(WhoSentIt);
        await ExpectLibraryAsync(page);
        await ExpectNoButtonHasTheFocusAsync(page);
        await AssertNoSidewaysScrollingAsync(page);
        Assert.Empty(await VideosAsync());

        await Button(page, "Get gist").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Said(page)).ToHaveCountAsync(0);
        await Expect(Field(page)).ToHaveValueAsync(string.Empty);
        Assert.Equal([Video], await VideosAsync());
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task What_is_no_video_stands_in_the_field_as_text(string engine, string screen)
    {
        const string Text = "<img src=x onerror=\"document.title='broken'\"> https://example.com/";
        var page = await OpenAsync(engine, screen);

        await ShareAsync(page, Text);

        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(NoVideo);
        await Expect(Field(page)).ToHaveValueAsync(Text);
        await Expect(Field(page)).ToHaveAccessibleDescriptionAsync(NoVideo);
        await Expect(Field(page)).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page).ToHaveTitleAsync("Winnow");
        await ExpectLibraryAsync(page);
        await ExpectNoButtonHasTheFocusAsync(page);
        await AssertNoSidewaysScrollingAsync(page);
        Assert.Empty(await VideosAsync());

        // It can be corrected there, and is then nothing special.
        await AddAsync(page, Link);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Said(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task When_nothing_arrived_that_is_said(string engine)
    {
        var page = await OpenAsync(engine, Screens.Phone);

        await ShareAsync(page, string.Empty);

        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(NothingArrived);
        await Expect(Field(page)).ToHaveValueAsync(string.Empty);
    }

    /// <summary>The field changes its place with the layout. What stands in it and at it goes along.</summary>
    [Theory]
    [EveryEngine]
    public async Task The_message_goes_along_when_the_layout_changes(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/?ask=" + Uri.EscapeDataString(Link));
        await Expect(page.GetByRole(AriaRole.Banner).Locator(".add-said")).ToHaveTextAsync(WhoSentIt);

        await page.SetViewportSizeAsync(360, 740);

        await Expect(page.Locator(".library-add .add-said")).ToHaveTextAsync(WhoSentIt);
        await Expect(Field(page)).ToHaveValueAsync(Link);
    }

    [Theory]
    [EveryEngine]
    public async Task Loading_the_page_again_says_nothing_a_second_time(string engine)
    {
        var page = await OpenAsync(engine, Screens.Phone, "/?ask=" + Uri.EscapeDataString(Link));
        await Expect(Said(page)).ToHaveTextAsync(WhoSentIt);
        await ExpectLibraryAsync(page);

        await page.ReloadAsync();

        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        await Expect(Said(page)).ToHaveCountAsync(0);
        await Expect(Field(page)).ToHaveValueAsync(string.Empty);
    }
}
