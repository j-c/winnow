using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Player;

/// <summary>US2: on a phone the player is docked under the bar, and the text scrolls below it.</summary>
public sealed class US2_DockedTests : PlayerTest
{
    /// <summary>What an owner would call "it has not moved": less than a line of text.</summary>
    private const double Line = 24;

    private static Task ScrollByAsync(IPage page, double by) => page.EvaluateAsync("by => scrollBy(0, by)", by);

    private static async Task<double> BarAsync(IPage page) => (await RestsAsync(page.Locator(".bar"))).Bottom;

    /// <summary>Under the bar, over the whole width, with its row; and nothing else is there.</summary>
    private static async Task IsDockedAsync(IPage page)
    {
        await Expect(ClosePlayer(page)).ToBeVisibleAsync();
        var (bar, window) = (await BarAsync(page), page.ViewportSize!);
        var (player, whole) = ((await Frame(page).BoundingBoxAsync())!, (await PlayerBox(page).BoundingBoxAsync())!);
        Assert.Equal((0d, bar, (double)window.Width), ((double)player.X, (double)player.Y, (double)player.Width));
        Assert.Equal(player.Width * 9 / 16, player.Height, 1d);
        Assert.Equal((0d, bar, (double)window.Width), ((double)whole.X, (double)whole.Y, (double)whole.Width));
        Assert.Equal(player.Height + 76, whole.Height, 2d); // the strip and the row
    }

    /// <summary>The whole of it can be read below the docked player.</summary>
    private static async Task IsWholeAsync(IPage page, ILocator block)
    {
        var (top, bottom) = await RestsAsync(block);
        var edge = (await RestsAsync(PlayerBox(page))).Bottom;
        Assert.True(top >= edge - 1 && bottom <= page.ViewportSize!.Height + 1, $"It stands from {top:F1} to {bottom:F1}, and only from {edge:F1} to {page.ViewportSize.Height} one can read.");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.LargePhone)]
    public async Task US2_S1_Before_a_press_the_picture_is_in_the_gist_and_nothing_is_docked(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync());

        await Expect(PlayerBox(page)).ToBeHiddenAsync();
        await Expect(page.Locator(".video-screen:visible")).ToHaveCountAsync(1);
        var (picture, suggestion, tldr) = (await RestsAsync(Gist(page).Locator(".video-box")), await RestsAsync(Gist(page).Locator(".suggestion")), await RestsAsync(Gist(page).Locator(".tldr")));
        Assert.True(suggestion.Bottom < picture.Top && picture.Bottom < tldr.Top, "The picture does not stand between the verdict and the TL;DR.");

        await ScrollByAsync(page, 600);
        Assert.True((await RestsAsync(Gist(page).Locator(".video-box"))).Bottom < 0, "The picture did not scroll away.");
    }

    /// <summary>
    /// SC-006. The key point whose time is pressed stands in the middle of the screen, where the player goes, or is only half in sight at the
    /// lower end.
    /// </summary>
    [Theory]
    [EveryEngine(Screens.Phone, "closed")]
    [EveryEngine(Screens.Phone, "ended")]
    [EveryEngine(Screens.LargePhone, "closed")]
    [EveryEngine(Screens.LargePhone, "ended")]
    public async Task US2_S2_S5_The_key_point_that_was_pressed_can_be_read_while_it_plays_and_afterwards(string engine, string screen, string how)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync());
        var entries = Entries(page);
        await Expect(entries).ToHaveCountAsync(15);
        var (bar, height) = (await BarAsync(page), page.ViewportSize!.Height);

        foreach (var (entry, second) in new[] { (entries.First, 0), (entries.Nth(7), 245), (entries.Last, 485) })
        {
            foreach (var from in new[] { (bar + height) / 2, bar + 30, height - 40d })
            {
                await ScrollByAsync(page, (await RestsAsync(entry)).Top - from);
                var before = await RestsAsync(entry);

                await entry.Locator(".time").ClickAsync();
                await IsDockedAsync(page);
                await IsWholeAsync(page, entry);
                var playing = await RestsAsync(entry);
                if (before.Top >= (await RestsAsync(PlayerBox(page))).Bottom && before.Bottom <= height)
                {
                    Assert.Equal(before.Top, playing.Top, 1d); // there was no reason to move it
                }

                await PlaysAsync(page, First, second);
                await (how == "ended" ? StandIn.DoAsync(page, "end()") : ClosePlayer(page).ClickAsync());
                await Expect(PlayerBox(page)).ToBeHiddenAsync();
                await Expect(PlayVideo(page)).ToHaveCountAsync(1);
                var after = await RestsAsync(entry);
                Assert.True(Math.Abs(after.Top - playing.Top) < Line, $"The key point at {second} stood at {before.Top:F0} px, then at {playing.Top:F0} px, and afterwards at {after.Top:F0} px.");
                await UntilAsync(async () => await StandIn.StateAsync(page) is 5 or 0, "the player stopped");
            }
        }

        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.LargePhone)]
    public async Task US2_S3_The_player_stays_and_the_text_runs_below_it(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync());
        await Entries(page).First.Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 0);
        await IsDockedAsync(page);

        await page.EvaluateAsync("scrollTo(0, 0)");
        await ShowsNothingElseAsync();
        Assert.True((await RestsAsync(Title(page))).Top >= (await RestsAsync(PlayerBox(page))).Bottom, "The title is behind the player.");
        for (var last = -1d; await ScrolledToAsync(page) > last;)
        {
            last = await ScrolledToAsync(page);
            await ScrollByAsync(page, 170);
            await RestsAsync(Title(page));
            await ShowsNothingElseAsync();
        }

        await IsDockedAsync(page); // also at the end of the gist
        await Expect(Button(About(page), "About this gist")).ToBeInViewportAsync();
        await AssertNoSidewaysScrollingAsync(page);
        Assert.Single(Player.Loads);

        // All that one can point at from the bar to the lower side of the row belongs to the player, and what follows belongs to the text.
        async Task ShowsNothingElseAsync() => Assert.Equal("[]", await page.EvaluateAsync<string>(
            """
            () => {
              const player = document.querySelector('.video-column')
              const { top, bottom } = player.getBoundingClientRect()
              const found = []
              for (let y = top + 1; y < bottom - 1; y += 9)
                for (let x = 1; x < innerWidth; x += 13)
                  if (!player.contains(document.elementFromPoint(x, y))) found.push(`${x} ${y}`)
              if (player.contains(document.elementFromPoint(innerWidth / 2, bottom + 2))) found.push('below it')
              return JSON.stringify(found)
            }
            """));
    }

    /// <summary>Longer than the 10 seconds after which a player without a word counts as failed, which holds only before it has played.</summary>
    [Theory]
    [EveryEngine]
    public async Task US2_S4_A_pause_changes_nothing_however_long_it_is(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedLongAsync());
        await Entries(page).Nth(4).Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 165);
        await StandIn.DoAsync(page, "pause()");
        var before = await RestsAsync(Entries(page).Nth(4));

        await AWhileAsync(page, 5_000);
        await ScrollByAsync(page, 300);
        await AWhileAsync(page, 5_600);

        await IsDockedAsync(page);
        Assert.Equal(before.Top - 300, (await RestsAsync(Entries(page).Nth(4))).Top, 1d);
        Assert.Equal(2, await StandIn.StateAsync(page));
        await Entries(page).Nth(6).Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 205);
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S5_Closed_in_the_middle_of_reading_the_text_stays_and_the_picture_is_back(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedLongAsync());
        await Entries(page).Nth(3).Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 125);
        await ScrollByAsync(page, 420); // further on than where it was pressed
        var read = Entries(page).Nth(8);
        var before = await RestsAsync(read);
        Assert.InRange(before.Top, 300, 740);

        await ClosePlayer(page).ClickAsync();

        await Expect(PlayerBox(page)).ToBeHiddenAsync();
        Assert.Equal(before.Top, (await RestsAsync(read)).Top, 1d);
        await Expect(PlayVideo(page)).ToBeFocusedAsync(); // which is far above, and does not bring the page there
        await ScrollByAsync(page, 40);
        Assert.Equal(before.Top - 40, (await RestsAsync(read)).Top, 1d); // nor does the next scroll take anything back
    }

    [Theory]
    [EveryEngine]
    public async Task From_the_picture_in_the_middle_of_the_screen_the_text_below_it_stays(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedLongAsync());
        var tldr = Gist(page).Locator(".tldr");
        await ScrollByAsync(page, (await RestsAsync(tldr)).Top - 400);
        var before = await RestsAsync(tldr);
        Assert.Equal(400, before.Top, 1d);

        await PlayVideo(page).ClickAsync();

        await PlaysAsync(page, First, 0);
        await IsDockedAsync(page);
        await Expect(Frame(page)).ToBeFocusedAsync();
        await Expect(page.Locator(".video-screen:visible")).ToHaveCountAsync(1);
        var playing = await RestsAsync(tldr);
        Assert.Equal(before.Top, playing.Top, Line);

        await ClosePlayer(page).ClickAsync();
        Assert.Equal(playing.Top, (await RestsAsync(tldr)).Top, Line);
        await Expect(PlayVideo(page)).ToBeInViewportAsync();
    }

    [Theory]
    [EveryEngine]
    public async Task From_the_top_one_sees_the_beginning_of_the_gist_below_it_and_afterwards(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedLongAsync());

        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await IsDockedAsync(page);
        await IsWholeAsync(page, Title(page));

        await ClosePlayer(page).ClickAsync();
        await RestsAsync(Title(page));
        await Expect(Title(page)).ToBeInViewportAsync(new() { Ratio = 1 });
        Assert.Equal(0, await ScrolledToAsync(page));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.LargePhone)]
    public async Task A_line_of_the_transcript_that_was_pressed_can_be_read_as_well(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync());
        await Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Transcript") }).ClickAsync();
        var line = page.Locator(".transcript li").Nth(31);
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(60);

        foreach (var below in new[] { 20d, 250, 600 })
        {
            await ReadAsync(line, below);
            await Time(line, "5:10").ClickAsync();
            await IsDockedAsync(page);
            await IsWholeAsync(page, line);
            await PlaysAsync(page, First, 310);
            var playing = await RestsAsync(line);

            await ClosePlayer(page).ClickAsync();
            await Expect(PlayerBox(page)).ToBeHiddenAsync();
            Assert.Equal(playing.Top, (await RestsAsync(line)).Top, Line);
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.LargePhone)]
    public async Task US2_S6_It_plays_in_its_place_and_fills_the_screen_only_with_its_own_button(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync());
        foreach (var n in new[] { 3, 5, 7, 9 })
        {
            var entry = Entries(page).Nth(n);
            await entry.Locator(".time").ClickAsync();
            await IsCurrentAsync(page, (await entry.Locator(".time").InnerTextAsync()).Trim());
            Assert.Equal("1", Player.Setting("playsinline"));
            await IsDockedAsync(page);
            Assert.False(await page.EvaluateAsync<bool>("document.fullscreenElement !== null"));
            var before = await RestsAsync(entry);

            await Expect(Frame(page)).ToHaveAttributeAsync("allow", new Regex("\\bfullscreen\\b"));
            if (engine == Browsers.WebKit)
            {
                return; // on a phone it knows only films that fill the screen, and has none here
            }

            await page.FrameLocator("iframe[title='Video player']").GetByRole(AriaRole.Button, new() { Name = "Full screen" }).ClickAsync();
            await UntilAsync(() => page.EvaluateAsync<bool>("document.fullscreenElement === document.querySelector('iframe')"), "the player filled the screen");
            await RestsAsync(entry); // the page has another size meanwhile, which nobody sees
            await page.EvaluateAsync("document.exitFullscreen()");
            await UntilAsync(() => page.EvaluateAsync<bool>("document.fullscreenElement === null"), "the page was back");

            await UntilAsync(() => page.EvaluateAsync<bool>("width => innerWidth === width", page.ViewportSize!.Width), "the window had its size again");
            await IsDockedAsync(page);
            var after = await RestsAsync(entry);
            Assert.True(Math.Abs(after.Top - before.Top) <= 1, $"Key point {n + 1} stood at {before.Top:F1} px, and after full screen at {after.Top:F1} px.");
        }

        Assert.Single(Player.Loads);
    }

    /// <summary>A narrow window on a large screen has the layout of a phone and a keyboard.</summary>
    [Theory]
    [EveryEngine]
    public async Task What_gets_the_focus_is_not_behind_the_player(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(560, "phone"), $"/items/{await SeedLongAsync()}");
        await PlayWithKeysAsync(Entries(page).Last.Locator(".time"));
        await PlaysAsync(page, First, 485);

        for (var n = 0; n < 14; n++)
        {
            var before = await page.Locator(":focus").ElementHandleAsync();
            await page.Keyboard.PressAsync("Shift+Tab");
            var focused = page.Locator(":focus");
            Assert.False(await focused.EvaluateAsync<bool>("(focused, before) => focused === before", before), $"Step {n + 1} went nowhere.");
            await UntilAsync(
                async () => (await RestsAsync(focused)).Top >= (await RestsAsync(PlayerBox(page))).Bottom - 1,
                () => $"what had the focus after {n + 1} steps could be seen");
        }
    }

    /// <summary>Firefox scrolls by itself only for what is nearly or completely out of sight.</summary>
    [Theory]
    [EveryEngine]
    public async Task What_gets_the_focus_half_behind_the_player_comes_out_from_there(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(560, "phone"), $"/items/{await SeedLongAsync()}");
        var (after, half) = (Time(KeyPoints(page), "6:05"), Time(KeyPoints(page), "5:25"));
        await PlayWithKeysAsync(after);
        await PlaysAsync(page, First, 365);
        await IsDockedAsync(page);
        var hidden = (await RestsAsync(PlayerBox(page))).Bottom - 22;
        await half.EvaluateAsync("(time, top) => scrollBy(0, time.getBoundingClientRect().top - top)", hidden);
        Assert.Equal(hidden, (await RestsAsync(half)).Top, 2.0);

        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(half).ToBeFocusedAsync();
        await UntilAsync(
            async () => (await RestsAsync(half)).Top >= (await RestsAsync(PlayerBox(page))).Bottom - 1,
            "all of what got the focus could be seen");
    }

    /// <summary>After a click on what is inside a link, such as its icon, Shift+Tab goes nowhere in WebKit. That is so on every page.</summary>
    private static async Task PlayWithKeysAsync(ILocator time)
    {
        await time.FocusAsync();
        await time.PressAsync("Enter");
    }
}
