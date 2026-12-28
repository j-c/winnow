using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Player;

/// <summary>US4: turning the device or giving the window another size changes how the player stands, and nothing for the video (FR-014, FR-016, FR-020).</summary>
public sealed class US4_TurnTests : PlayerTest
{
    /// <summary>A size of the window for each way to stand, in all four layouts.</summary>
    private static readonly (int Width, int Height, string Place)[] EachPlace =
        [(1440, 900, "column"), (820, 900, "column"), (360, 740, "docked"), (640, 400, "beside"), (360, 400, "above"), (700, 900, "docked"), (2560, 1000, "column")];

    [Theory]
    [EveryEngine(true)]
    [EveryEngine(false)]
    public async Task US4_S1_S2_Through_every_layout_and_back_the_video_goes_on(string engine, bool isPlaying)
    {
        var page = await OpenAsync(engine, Screens.Window(1440, "desktop"), $"/items/{await SeedLongAsync()}");
        await Entries(page).Nth(4).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "2:45");
        if (!isPlaying)
        {
            await StandIn.DoAsync(page, "pause()");
            await Expect(Current(page)).ToContainTextAsync("Paused");
        }

        var commands = await StandIn.CommandsAsync(page);
        var last = await StandIn.TimeAsync(page);
        foreach (var (width, height, place) in EachPlace.Concat(EachPlace.Reverse()))
        {
            await ResizeAsync(page, width, height);
            Assert.Equal(place, await PlaceAsync(page));

            var time = await StandIn.TimeAsync(page);
            Assert.True(isPlaying ? time > last : time == last, $"{width} × {height}: from {last} to {time}.");
            Assert.Equal(isPlaying ? 1 : 2, await StandIn.StateAsync(page));
            Assert.True((await Frame(page).BoundingBoxAsync()) is { Width: >= 200, Height: >= 200 }, $"{width} × {height}: the player is not there.");
            last = time;
        }

        Assert.Single(Player.Loads);
        Assert.Equal(commands, await StandIn.CommandsAsync(page));
        await IsCurrentAsync(page, "2:45");
        await Expect(Current(page)).ToContainTextAsync(isPlaying ? "Now playing" : "Paused");
    }

    [Theory]
    [EveryEngine(740, 360)]
    [EveryEngine(740, 308)]
    [EveryEngine(568, 320)]
    public async Task US4_S3_On_its_side_player_and_text_are_side_by_side_and_only_the_text_scrolls(string engine, int width, int height)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedLongAsync());
        await ResizeAsync(page, width, height);
        await Entries(page).Nth(4).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "2:45");
        await RestsAsync(Current(page));

        var (gist, player) = ((await Gist(page).BoundingBoxAsync())!, (await PlayerBox(page).BoundingBoxAsync())!);
        Assert.Equal(width / 2d, gist.Width, 1d);
        Assert.True(gist.X + gist.Width <= player.X + 1, "The text goes on under the player.");
        await IsWholeAsync(page);

        foreach (var to in new[] { 0, 500, 100_000 })
        {
            await ScrollToAsync(page, to);
            await RestsAsync(Current(page));
            var (whole, bar) = ((await PlayerBox(page).BoundingBoxAsync())!, (await page.Locator(".bar").BoundingBoxAsync())!);
            Assert.Equal(bar.Y + bar.Height, whole.Y, 1d);
            Assert.True(whole.Y + whole.Height <= height + 1, $"Scrolled to {to}, the player and its row end at {whole.Y + whole.Height} of {height}.");
        }

        await ClosePlayer(page).ClickAsync();
        await Expect(PlayerBox(page)).ToBeHiddenAsync();
        Assert.Equal(width, (await Gist(page).BoundingBoxAsync())!.Width, 1d);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.LargePhone)]
    public async Task US4_S4_The_current_key_point_is_whole_after_every_turn_and_the_page_still_follows(string engine, string screen)
    {
        var page = await PlayFromTheThirdAsync(engine, screen);
        var (width, height) = (Screens.Named(screen).Width, Screens.Named(screen).Height);

        foreach (var entry in FromTheThird[1..7])
        {
            await RunsIntoAsync(page, entry);
            await StandIn.DoAsync(page, "pause()"); // the next one is not to come while it is turned
            foreach (var isOnItsSide in new[] { true, false })
            {
                await (isOnItsSide ? ResizeAsync(page, height, width) : ResizeAsync(page, width, height));
                Assert.Equal(isOnItsSide ? "beside" : "docked", await PlaceAsync(page));
                await IsWholeAsync(page);
                await Expect(BackToNow(page)).ToHaveCountAsync(0);
            }

            await StandIn.DoAsync(page, "play()");
        }

        await RunsIntoAsync(page, FromTheThird[7]);
        await IsWholeAsync(page);
        await ResizeAsync(page, height, width); // and it follows on its side as well
        await RunsIntoAsync(page, FromTheThird[8]);
        await IsWholeAsync(page);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    public async Task Whoever_has_scrolled_away_stays_where_they_read_when_the_device_is_turned(string engine, string screen)
    {
        var page = await PlayFromTheThirdAsync(engine, screen);
        await StandIn.DoAsync(page, "pause()");
        await ScrollToAsync(page, await ScrolledToAsync(page) + await BelowTheEdgeAsync() + 10); // so the first 10 px of it are away
        await Expect(BackToNow(page)).ToBeVisibleAsync();
        Assert.Equal(-10, await BelowTheEdgeAsync(), 1d);
        var (width, height) = (Screens.Named(screen).Width, Screens.Named(screen).Height);

        foreach (var isOnItsSide in new[] { true, false })
        {
            await (isOnItsSide ? ResizeAsync(page, height, width) : ResizeAsync(page, width, height));
            Assert.Equal(-10, await BelowTheEdgeAsync(), 1.5d);
            await Expect(BackToNow(page)).ToBeVisibleAsync();
        }

        async Task<double> BelowTheEdgeAsync() => (await RestsAsync(Entries(page).Nth(4))).Top - (await SeenAsync(page)).Top;
    }

    /// <summary>What can be seen of the player, from 0 to 1.</summary>
    private static Task<double> InSightAsync(IPage page) => page.EvaluateAsync<double>(
        """
        () => {
          const { top, bottom, height } = document.querySelector('iframe').getBoundingClientRect()
          return Math.max(0, Math.min(bottom, innerHeight) - Math.max(top, document.querySelector('.bar').getBoundingClientRect().bottom)) / height
        }
        """);

    /// <summary>FR-014 and research R12: as at 400% zoom, where nothing can stay in sight while one reads.</summary>
    [Theory]
    [EveryEngine]
    public async Task In_a_low_and_narrow_window_it_scrolls_with_the_text_and_comes_into_sight_before_it_starts(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(320, "phone", 180), $"/items/{await SeedLongAsync()}");
        var seenAtLoad = double.NaN;
        await page.Context.RouteAsync($"{StandIn.Server}/embed/**", async route =>
        {
            seenAtLoad = await InSightAsync(page);
            await route.FallbackAsync();
        });
        await ReadAsync(Entries(page).Nth(7), 10);

        await Entries(page).Nth(7).Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 245);
        Assert.True(seenAtLoad > 0.5, $"When it was loaded, {seenAtLoad:P0} of it could be seen.");
        Assert.Equal("above", await PlaceAsync(page));

        // It scrolls with the text, and what floats is never over it.
        await IsCurrentAsync(page, "4:05");
        await StandIn.DoAsync(page, "pause()");
        var at = (await Frame(page).BoundingBoxAsync())!.Y;
        for (var to = 0; to <= 600; to += 20)
        {
            await ScrollToAsync(page, to);
            await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
            var player = (await PlayerBox(page).BoundingBoxAsync())!;
            Assert.Equal(at - to, (await Frame(page).BoundingBoxAsync())!.Y, 1d);
            var button = await BackToNow(page).CountAsync() == 0 ? null : await BackToNow(page).BoundingBoxAsync();
            Assert.True(button is null || button.Y >= player.Y + player.Height, $"Scrolled to {to}, \"Back to now\" is over the player.");
        }

        await BackToNow(page).ClickAsync();
        await RestsAsync(Current(page));
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
        Assert.Equal(0, await InSightAsync(page));

        await ReadAsync(Entries(page).Nth(9), 10);
        await Entries(page).Nth(9).Locator(".time").ClickAsync(); // of the open video
        await PlaysAsync(page, First, 325);
        Assert.InRange(await InSightAsync(page), 0.5, 1);

        await ClosePlayer(page).ClickAsync();
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        Assert.InRange(await InSightAsync(page), 0.5, 1);
        Assert.Single(Player.Loads);
    }
}
