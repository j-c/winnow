using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US2: what stands in which column, and that each scrolls by itself (FR-010 to FR-013, FR-021).</summary>
public sealed class US2_ColumnsTests : InterfaceTest
{
    private static ILocator Transcript(IPage page) => page.Locator(".transcript-column");

    private static ILocator Dialog(IPage page) => page.GetByRole(AriaRole.Dialog, new() { Name = "Library" });

    private async Task<string> SeedAsync(int others = 0)
    {
        StartApp();
        var id = await App.SeedGistAsync(
            "aaaaaaaaaaa", "How the machine works", additions: [new(100, "The demonstration of the machine", AdditionKind.Substance)],
            reason: "There is more to see than to say, in every one of its parts, and that is a sentence longer than a line.", captionLines: 300, cancellationToken: Ct);
        for (var i = 1; i <= others; i++)
        {
            await App.SeedGistAsync($"video{i:D6}", $"Gist number {i:D2}", additions: [], cancellationToken: Ct);
        }

        return id;
    }

    /// <summary>The columns fill the window, and only they scroll: nothing can be pulled up from behind them.</summary>
    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task Behind_the_columns_nothing_scrolls(string engine, string screen)
    {
        StartApp();
        await App.SeedDoneItemsAsync(12, cancellationToken: Ct);
        var id = await App.SeedGistAsync(
            "aaaaaaaaaaa", "A gist",
            additions: [.. Enumerable.Range(1, 12).Select(i => new Addition(i * 100, $"Something to see, number {i}", AdditionKind.Substance))],
            captionLines: 200, cancellationToken: Ct);
        await Api.RateAsync(id, "skip", Ct); // more to see above the key points, so that they begin below the window
        var page = await OpenAsync(engine, screen);
        await page.SetViewportSizeAsync(Screens.Named(screen).Width, 620);
        await Expect(Rows(page)).ToHaveCountAsync(13);
        Assert.Equal(0, await page.EvaluateAsync<int>(ScrollsBehind));

        await page.GotoAsync("/items/" + id);
        await OpenAboutAsync(page);
        await Expect(Gist(page).Locator(".moment").Filter(new() { HasText = "Something to see, number 12" })).ToHaveCountAsync(1);
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(200);

        Assert.Equal(0, await page.EvaluateAsync<int>(ScrollsBehind));
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.TabletOnItsSide)]
    public async Task US2_S2_A_strip_of_pictures_opens_the_full_list_over_the_page(string engine, string screen)
    {
        var id = await SeedAsync(others: 3);
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        var strip = page.Locator(".strip-item").GetByRole(AriaRole.Link);
        await Expect(strip).ToHaveCountAsync(4);
        await Expect(strip.Nth(0)).ToHaveAccessibleNameAsync("Gist number 03");
        await Expect(strip.Nth(3)).ToHaveAttributeAsync("aria-current", "page");
        await Expect(Rows(page).First).ToBeHiddenAsync();

        // Closing changes nothing.
        await Button(page, "Show the list").ClickAsync();
        await Expect(Dialog(page).Locator(".row")).ToHaveCountAsync(4);
        await Expect(Dialog(page).Locator(".row").First).ToContainTextAsync("Suggestion: Watch");
        await Button(Dialog(page), "Close").ClickAsync();
        await Expect(Dialog(page)).ToHaveCountAsync(0);
        await Button(page, "Show the list").ClickAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(Dialog(page)).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");

        // Choosing closes it, and a picture in the strip chooses as well.
        await Button(page, "Show the list").ClickAsync();
        await Dialog(page).GetByRole(AriaRole.Link, new() { Name = "Gist number 02" }).ClickAsync();
        await Expect(Dialog(page)).ToHaveCountAsync(0);
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Gist number 02");
        await strip.Nth(0).ClickAsync();
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Gist number 03");
        await Expect(strip.Nth(0)).ToHaveAttributeAsync("aria-current", "page");
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S2_A_long_strip_starts_at_the_open_gist(string engine)
    {
        var id = await SeedAsync(others: 35);

        var page = await OpenAsync(engine, Screens.Tablet, $"/items/{id}");

        await Expect(page.Locator(".strip-item [aria-current]")).ToBeInViewportAsync();
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S3_At_21_to_9_the_transcript_has_its_own_column_and_lines_are_no_longer_than_on_a_laptop(string engine)
    {
        var id = await SeedAsync();
        var page = await OpenAsync(engine, Screens.Wide, $"/items/{id}");
        await Expect(Transcript(page).GetByRole(AriaRole.Heading)).ToHaveTextAsync("Transcript (English, written by people)");
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(300);
        var video = (await page.Locator(".video-column").BoundingBoxAsync())!;
        var transcript = (await Transcript(page).BoundingBoxAsync())!;
        Assert.True(transcript.X >= video.X + video.Width - 1, "The transcript is not beside the video.");
        Assert.Equal(video.Y, transcript.Y, 1.0);
        await OpenSuggestionAsync(page);
        var wide = await LineAsync(page);

        await page.SetViewportSizeAsync(1440, 900);
        await Expect(page.Locator("[data-layout=desktop]")).ToHaveCountAsync(1);
        var laptop = await LineAsync(page);

        // "No longer than on a laptop" is meant for reading: about 760 px for the column with its margins (FR-010).
        Assert.InRange(wide, 300, 760);
        Assert.InRange(laptop, 300, 760);

        static async Task<double> LineAsync(IPage page) => (await Gist(page).GetByText("There is more to see than to say").BoundingBoxAsync())!.Width;
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task Each_column_scrolls_by_itself_and_the_page_does_not(string engine, string screen)
    {
        var id = await SeedAsync(others: 30);
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        await page.SetViewportSizeAsync(page.ViewportSize!.Width, 600);
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(300);
        ILocator[] columns = [page.Locator(".list-column"), Gist(page), Transcript(page)];

        for (var i = 0; i < columns.Length; i++)
        {
            await columns[i].EvaluateAsync("e => { e.scrollTop = 0; }");
        }

        for (var i = 0; i < columns.Length; i++)
        {
            if (engine == "webkit" && screen == Screens.Tablet)
            {
                await columns[i].EvaluateAsync("e => e.scrollBy(0, 200)"); // Playwright has no wheel for it
            }
            else
            {
                await columns[i].HoverAsync();
                await page.Mouse.WheelAsync(0, 200);
            }

            await UntilAsync(async () => await ScrolledAsync(columns[i]) > 0, "the column scrolled");
            for (var other = i + 1; other < columns.Length; other++)
            {
                Assert.Equal(0, await ScrolledAsync(columns[other]));
            }
        }

        Assert.Equal(0, await page.EvaluateAsync<int>("Math.round(document.scrollingElement.scrollTop)"));
        await Expect(page.GetByRole(AriaRole.Banner)).ToBeInViewportAsync();
        await Expect(page.Locator(".video-column").GetByRole(AriaRole.Link)).ToBeInViewportAsync();
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task A_key_point_marks_its_line_in_the_transcript_and_the_gist_stays(string engine, string screen)
    {
        var id = await SeedAsync();
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        await page.SetViewportSizeAsync(page.ViewportSize!.Width, 700);
        var link = Gist(page).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Third point" }).GetByRole(AriaRole.Link, new() { Name = "In transcript" });
        await link.ScrollIntoViewIfNeededAsync();

        var before = await ClickInAsync(Gist(page), link);

        var line = await CurrentLineAsync(page);
        await Expect(line).ToContainTextAsync("seeded sentence number 40");
        await Expect(line).ToBeInViewportAsync();
        Assert.Equal(before, await ScrolledAsync(Gist(page)));
        await Expect(link).ToBeInViewportAsync();

        // The same link leads there again after the owner has scrolled away.
        await Transcript(page).EvaluateAsync("e => { e.scrollTop = 0; }");
        await Expect(line).Not.ToBeInViewportAsync();
        await link.ClickAsync();
        await Expect(line).ToBeInViewportAsync();
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task The_place_of_the_video_has_its_shape_before_during_and_after_its_picture_loads(string engine, string screen)
    {
        var id = await SeedAsync();
        var context = await NewContextAsync(engine, Screens.Named(screen).Options(engine));
        var picture = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await context.RouteAsync("https://*.ytimg.com/**", async route =>
        {
            await picture.Task;
            await route.FulfillAsync(new() { ContentType = "image/svg+xml", Body = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"120\" height=\"90\"/>" });
        });
        var page = await context.NewPageAsync();
        await page.GotoAsync($"/items/{id}", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        var place = page.Locator(".video-column .video-screen:visible");
        var link = page.Locator(".video-column").GetByRole(AriaRole.Link, new() { Name = "Watch on YouTube" });
        await Expect(link).ToBeVisibleAsync();
        var (placeBefore, linkBefore) = ((await place.BoundingBoxAsync())!, (await link.BoundingBoxAsync())!);
        Assert.Equal(16.0 / 9, placeBefore.Width / placeBefore.Height, 0.02);

        picture.SetResult();
        await UntilAsync(() => place.Locator("img").EvaluateAsync<bool>("i => i.complete && i.naturalWidth === 120"), "the picture was there");

        var (placeAfter, linkAfter) = ((await place.BoundingBoxAsync())!, (await link.BoundingBoxAsync())!);
        Assert.Equal((placeBefore.Y, placeBefore.Width, placeBefore.Height), (placeAfter.Y, placeAfter.Width, placeAfter.Height));
        Assert.Equal((linkBefore.Y, linkBefore.Width, linkBefore.Height), (linkAfter.Y, linkAfter.Width, linkAfter.Height));
        Assert.True(placeAfter.Width >= 200 && placeAfter.Height >= 200, "The player that takes this place is too small for YouTube (006 FR-015).");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US2_S9_Nothing_announces_what_Winnow_cannot_do_yet(string engine, string screen)
    {
        var id = await SeedAsync(others: 1);
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        await Expect(Gist(page)).ToContainTextAsync("Key points");

        var missing = new Regex(@"\b(pause|search|archive|export|copy|share|next|previous|resume|soon)\b", RegexOptions.IgnoreCase);
        foreach (var role in new[] { AriaRole.Button, AriaRole.Link, AriaRole.Searchbox, AriaRole.Tab, AriaRole.Menuitem })
        {
            await Expect(page.GetByRole(role, new() { NameRegex = missing })).ToHaveCountAsync(0);
        }

        await Expect(page.Locator("iframe, video, audio, canvas, [disabled]")).ToHaveCountAsync(0);
        Assert.DoesNotMatch(new Regex("coming soon|not yet available", RegexOptions.IgnoreCase), await page.InnerTextAsync("body"));
    }
}
