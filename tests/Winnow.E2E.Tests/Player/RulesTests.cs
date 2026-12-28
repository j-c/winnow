using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Player;

/// <summary>What YouTube asks of a page with its player (FR-015, research R12): at least 200 × 200 px, and nothing in front of any part of it.</summary>
public sealed class RulesTests : PlayerTest
{
    /// <summary>What is wrong with the player as it stands now: its size, or a point of it at which something else is in front.</summary>
    private static Task<string> FaultsAsync(IPage page, bool isWhole = true) => page.EvaluateAsync<string>(
        """
        (isWhole) => {
          const frame = document.querySelector('iframe')
          const { left, top, right, bottom, width, height } = frame.getBoundingClientRect()
          const faults = []
          if (width < 200 || height < 200) faults.push(`only ${width} × ${height}`)
          if (isWhole && (left < 0 || top < 0 || right > innerWidth + 0.5 || bottom > innerHeight + 0.5)) faults.push(`not whole on the screen: ${left} ${top} ${right} ${bottom}`)
          for (let down = 0; down <= 12; down++)
            for (let along = 0; along <= 16; along++) {
              const [x, y] = [left + 1 + (width - 2) * along / 16, top + 1 + (height - 2) * down / 12]
              if (!isWhole && y >= innerHeight) continue
              const front = document.elementFromPoint(x, y)
              if (front !== frame) faults.push(`${front?.className || front?.tagName} at ${Math.round(x)} ${Math.round(y)}`)
            }
          return faults.slice(0, 5).join(', ')
        }
        """,
        isWhole);

    private static async Task KeepsTheRulesAsync(IPage page, string where, bool isWhole = true)
    {
        var faults = await FaultsAsync(page, isWhole);
        Assert.True(faults.Length == 0, $"{where}: {faults}");
    }

    [Theory]
    [EveryEngine]
    public async Task At_every_width_the_player_is_large_enough_and_nothing_is_in_front_of_it(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(320, "phone"), $"/items/{await SeedLongAsync()}");
        await Entries(page).First.Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 0);

        // Every 40 px, and at both sides of each limit.
        int[] widths = [.. Enumerable.Range(0, 58).Select(n => 320 + (n * 40)).Concat([559, 767, 768, 1279, 2399, 3440]).Order()];
        foreach (var width in widths)
        {
            await ResizeAsync(page, width, 900);
            await KeepsTheRulesAsync(page, $"{width} px wide");
            await AssertNoSidewaysScrollingAsync(page);
            var close = (await ClosePlayer(page).BoundingBoxAsync())!;
            Assert.True(close is { Width: >= 44, Height: >= 44 } && close.X >= 0 && close.X + close.Width <= width, $"{width} px wide: \"Close player\" is {close.Width} × {close.Height} at {close.X}.");
        }

        Assert.Single(Player.Loads);
    }

    /// <summary>FR-012: a third of the height is left for the text. The lowest docked player has its 200 px.</summary>
    [Theory]
    [EveryEngine]
    public async Task Docked_it_is_as_wide_as_the_window_or_as_leaves_a_third_of_the_height(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(360, "phone"), $"/items/{await SeedLongAsync()}");
        await Entries(page).First.Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 0);

        foreach (var (width, height) in new[] { (360, 464), (360, 740), (440, 956), (559, 480), (599, 620), (700, 600), (700, 700), (700, 900), (767, 600), (767, 1200) })
        {
            await ResizeAsync(page, width, height);
            await KeepsTheRulesAsync(page, $"{width} × {height}");
            var (player, whole) = ((await Frame(page).BoundingBoxAsync())!, (await PlayerBox(page).BoundingBoxAsync())!);
            Assert.True(whole.Y + whole.Height <= (height * 2 / 3d) + 2, $"{width} × {height}: the player ends at {whole.Y + whole.Height}, and that leaves less than a third.");
            Assert.True(player.Width == width || player.Height == 200 || whole.Y + whole.Height >= (height * 2 / 3d) - 2, $"{width} × {height}: the player is only {player.Width} × {player.Height}.");
            Assert.Equal(width / 2d, player.X + (player.Width / 2), 1d); // in the middle
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.PhoneOnItsSide)]
    [EveryEngine(Screens.LargePhone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task While_the_text_is_scrolled_nothing_comes_in_front_of_the_player(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync());
        if (Screens.Named(screen).Layout == "phone")
        {
            await Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new("^Transcript") }).ClickAsync();
        }

        await OpenAboutAsync(page);
        await OpenSuggestionAsync(page);
        await Entries(page).Nth(4).Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 165);

        for (var part = 0; part <= 20; part++)
        {
            await page.EvaluateAsync(
                """
                (part) => {
                  for (const e of [document.scrollingElement, ...document.querySelectorAll('[data-scrolls]')]) e.scrollTop = (e.scrollHeight - e.clientHeight) * part
                  return new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done)))
                }
                """,
                part / 20d);
            await KeepsTheRulesAsync(page, $"scrolled to {part * 5}%");
        }
    }

    /// <summary>FR-014: on its side, and where a window is too low and too narrow for that.</summary>
    [Theory]
    [EveryEngine]
    public async Task Beside_and_above_the_text_it_is_large_enough_and_nothing_is_in_front_of_it(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(640, "phone"), $"/items/{await SeedLongAsync()}");
        await Entries(page).First.Locator(".time").ClickAsync();
        await PlaysAsync(page, First, 0);

        foreach (var (width, height) in new[] { (560, 308), (560, 400), (568, 320), (640, 360), (740, 360), (767, 599), (767, 308) })
        {
            await ResizeAsync(page, width, height);
            Assert.Equal("beside", await PlaceAsync(page));
            await KeepsTheRulesAsync(page, $"{width} × {height}");
            await AssertNoSidewaysScrollingAsync(page);
        }

        foreach (var (width, height) in new[] { (320, 180), (320, 307), (559, 463), (560, 307), (767, 200) })
        {
            await ResizeAsync(page, width, height);
            await RestsAsync(Current(page)); // it is shown after every turn
            await ScrollToAsync(page, 0);
            Assert.Equal("above", await PlaceAsync(page));
            await KeepsTheRulesAsync(page, $"{width} × {height}", isWhole: false);
            await AssertNoSidewaysScrollingAsync(page);
        }

        Assert.Single(Player.Loads);
    }
}
