using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US1: the button that plays only the marked points, and what it says (FR-001, FR-002).</summary>
public sealed class US1_ButtonTests : MarkedTest
{
    private static ILocator VideoButtons(IPage page) => page.Locator(".video-picture").GetByRole(AriaRole.Button);

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S1_It_stands_beside_Play_video_and_says_how_many_and_how_long(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedThreeAsync());

        await Expect(VideoButtons(page)).ToHaveCountAsync(2);
        await Expect(VideoButtons(page).Nth(0)).ToHaveAccessibleNameAsync("Play video");
        await Expect(VideoButtons(page).Nth(1)).ToHaveAccessibleNameAsync("Play the 3 marked points · 4 min"); // 30, 30 and 170 seconds
        await Expect(WatchOnYouTube(page)).ToHaveCountAsync(1);
        var (first, second) = ((await PlayVideo(page).BoundingBoxAsync())!, (await PlayMarked(page).BoundingBoxAsync())!);
        Assert.True(second.X > first.X || second.Y > first.Y, "It does not stand after the other one."); // below it, where a font is wide
        Assert.True(second is { Width: >= 43.9f, Height: >= 43.9f }, $"It is {second.Width} × {second.Height}."); // Firefox says 43.99997 for 44
        await Expect(page.Locator("iframe")).ToHaveCountAsync(0);
        await AssertNoSidewaysScrollingAsync(page);
    }

    /// <summary>"Play the" is left out for the eye only.</summary>
    [Theory]
    [EveryEngine(320, true)]
    [EveryEngine(360, true)]
    [EveryEngine(440, false)]
    public async Task Where_there_is_little_room_a_screen_reader_still_gets_all_of_it(string engine, int width, bool isShort)
    {
        var page = await OpenAsync(engine, Screens.Window(width, "phone"), $"/items/{await SeedThreeAsync()}");

        await Expect(PlayMarked(page)).ToHaveAccessibleNameAsync("Play the 3 marked points · 4 min");
        var seen = (await PlayMarked(page).GetByText("Play the", new() { Exact = true }).BoundingBoxAsync())!.Width;
        Assert.True(isShort ? seen <= 1 : seen > 30, $"{seen} px of \"Play the\" can be seen.");
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone, "watch")]
    [EveryEngine(Screens.Laptop, "watch")]
    [EveryEngine(Screens.Laptop, "skip")]
    public async Task US1_S7_A_gist_without_marks_says_nothing_about_it(string engine, string screen, string verdict)
    {
        var page = await OpenGistAsync(engine, screen, await SeedUnmarkedAsync(verdict: verdict));

        await Expect(VideoButtons(page)).ToHaveCountAsync(1);
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await Expect(page.GetByText("marked point")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S8_With_one_marked_point_it_does_not_count(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLastAsync());

        await Expect(PlayMarked(page)).ToHaveAccessibleNameAsync("Play the marked point · 3 min"); // from 6:40 to the end at 10:00
    }

    [Theory]
    [EveryEngine]
    public async Task It_leaves_out_the_minutes_only_when_it_needs_a_length_that_nobody_knows(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedLastAsync(durationSeconds: null));
        await Expect(PlayMarked(page)).ToHaveAccessibleNameAsync("Play the marked point");

        var other = await SeedThreeAsync(Second, durationSeconds: null);
        await page.GotoAsync($"/items/{other}");
        await Expect(PlayMarked(page)).ToHaveAccessibleNameAsync("Play the 3 marked points · 4 min");
    }

    /// <summary>The marks are those of the suggestion, whatever the owner thinks of the video.</summary>
    [Theory]
    [EveryEngine]
    public async Task It_goes_by_the_suggestion_and_not_by_the_verdict_of_the_owner(string engine)
    {
        var (marked, unmarked) = (await SeedThreeAsync(), await SeedUnmarkedAsync());
        await Api.RateAsync(marked, "watch", Ct);
        await Api.RateAsync(unmarked, "skim", Ct);

        var page = await OpenGistAsync(engine, Screens.Laptop, marked);
        await Expect(PlayMarked(page)).ToBeVisibleAsync();

        await ChooseAsync(page, Screens.Laptop, "Whole and good");
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await Expect(PlayMarked(page)).ToHaveCountAsync(0);
    }
}
