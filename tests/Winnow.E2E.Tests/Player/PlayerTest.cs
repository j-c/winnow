using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.E2E.Tests.Interface;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>What the tests of the video player have in common (specs/006-video-player/contracts/ui.md).</summary>
public abstract class PlayerTest : InterfaceTest
{
    protected const string First = "aaaaaaaaaaa";
    protected const string Second = "bbbbbbbbbbb";
    protected const string Third = "ccccccccccc";

    protected PlayerTest() => Player = new StandIn();

    protected new StandIn Player
    {
        get => base.Player!;
        init => base.Player = value;
    }

    /// <summary>Key points at 0:00, 3:20 and 6:40, a marked part of what watching adds at 1:40 among them, and one at 5:00 that is not.</summary>
    protected Task<string> SeedAsync(string video = First, string title = "Rye at home")
    {
        StartApp();
        return App.SeedGistAsync(
            video, title, additions: [new(100, "A look at the oven", AdditionKind.Substance), new(300, "A word from the baker", AdditionKind.Substance)],
            verdict: "skim", marks: ["A1"], cancellationToken: Ct);
    }

    /// <summary>With 15 entries under "Key points", the marked parts of what watching adds among them, so that it is several screens long.</summary>
    protected Task<string> SeedLongAsync(string video = First, string title = "How the machine works")
    {
        StartApp();
        string[] all = [.. Enumerable.Range(1, 12).Select(n => $"A{n}")];
        return App.SeedGistAsync(
            video, title,
            additions: [.. Enumerable.Range(1, 12).Select(n => new Addition((n * 40) + 5, $"Something to see, number {n}, which takes some words to say what it is", AdditionKind.Substance))],
            verdict: "skim", marks: all, cancellationToken: Ct);
    }

    protected async Task<IPage> OpenGistAsync(string engine, string screen, string id)
    {
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        await Expect(Title(page)).ToBeVisibleAsync();
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await MarkPageAsync(page);
        return page;
    }

    protected static ILocator Title(IPage page) => Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 });

    protected static ILocator PlayVideo(IPage page) => Button(page, "Play video");

    protected static ILocator WatchOnYouTube(IPage page) => page.GetByRole(AriaRole.Link, new() { Name = "Watch on YouTube" });

    protected static ILocator ClosePlayer(IPage page) => Button(page, "Close player");

    protected static ILocator Frame(IPage page) => page.Locator("iframe[title='Video player']");

    protected static ILocator KeyPoints(IPage page) => Gist(page).GetByRole(AriaRole.Region, new() { Name = "Key points" });

    protected static ILocator Time(ILocator within, string time) => within.GetByRole(AriaRole.Link, new() { Name = $"Play from {time}", Exact = true });

    /// <summary>The entries under "Key points", in the order of the video.</summary>
    protected static ILocator Entries(IPage page) => KeyPoints(page).Locator(".moment");

    /// <summary>The entry that the video is at.</summary>
    protected static ILocator Current(IPage page) => Gist(page).Locator(".moment[aria-current=true]");

    protected static ILocator BackToNow(IPage page) => page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Back to now") });

    /// <summary>Waits until exactly the entry with this time is the current one.</summary>
    protected static async Task IsCurrentAsync(IPage page, string time)
    {
        await Expect(Current(page).Locator(".time")).ToHaveAttributeAsync("aria-label", $"Play from {time}");
        await Expect(Current(page)).ToHaveCountAsync(1);
    }

    /// <summary>The entries from the third on, with the second of each.</summary>
    protected static readonly (string Time, int Second)[] FromTheThird = [("1:25", 85), ("2:05", 125), ("2:45", 165), ("3:20", 200), ("3:25", 205), ("4:05", 245), ("4:45", 285), ("5:25", 325), ("6:05", 365)];

    /// <summary>What scrolls the gist: the page on a phone, and its column elsewhere.</summary>
    protected const string Scroller = "(document.documentElement.dataset.layout === 'phone' ? document.scrollingElement : document.querySelector('.gist-column'))";

    protected static Task<double> ScrolledToAsync(IPage page) => page.EvaluateAsync<double>($"{Scroller}.scrollTop");

    protected static Task ScrollToAsync(IPage page, double to) => page.EvaluateAsync($"to => {{ {Scroller}.scrollTop = to }}", to);

    /// <summary>A gist whose key points do not fit into the window by far. A window lower than 600 px would be a phone.</summary>
    protected async Task<IPage> OpenLongAsync(string engine, string screen, int? height = null, string title = "How the machine works")
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync(title: title));
        await page.SetViewportSizeAsync(Screens.Named(screen).Width, height ?? (screen == Screens.Phone ? 740 : 600));
        return page;
    }

    /// <summary>From the third key point on, which stands in the middle of what can be seen.</summary>
    protected async Task<IPage> PlayFromTheThirdAsync(string engine, string screen)
    {
        var page = await OpenLongAsync(engine, screen);
        await ReadAsync(Entries(page).Nth(2), 200);
        await Entries(page).Nth(2).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "1:25");
        return page;
    }

    /// <summary>Lets the video run into an entry.</summary>
    protected static async Task RunsIntoAsync(IPage page, (string Time, int Second) entry)
    {
        await StandIn.DoAsync(page, $"move({entry.Second - 1})");
        await IsCurrentAsync(page, entry.Time);
        await RestsAsync(Current(page));
    }

    /// <summary>What one can see of the gist: from the bar, the docked player or the top of its column to the lower end.</summary>
    protected static async Task<(double Top, double Bottom)> SeenAsync(IPage page)
    {
        var edges = await page.EvaluateAsync<double[]>(
            """
            () => {
              if (document.documentElement.dataset.layout !== 'phone') {
                const { top, bottom } = document.querySelector('.gist-column').getBoundingClientRect()
                return [top, bottom]
              }
              const player = document.querySelector('.video-column').getBoundingClientRect()
              const isDocked = document.documentElement.dataset.player === 'docked' && player.height > 0
              return [(isDocked ? player : document.querySelector('.bar').getBoundingClientRect()).bottom, innerHeight]
            }
            """);
        return (edges[0], edges[1]);
    }

    protected static async Task IsWholeAsync(IPage page)
    {
        var ((top, bottom), seen) = (await RestsAsync(Current(page)), await SeenAsync(page));
        Assert.True(top >= seen.Top - 1 && bottom <= seen.Bottom + 1, $"The current one stands from {top:F1} to {bottom:F1}, and one sees from {seen.Top:F1} to {seen.Bottom:F1}.");
    }

    /// <summary>How the player stands: <c>column</c>, <c>docked</c>, <c>beside</c> or <c>above</c>.</summary>
    protected static Task<string> PlaceAsync(IPage page) => page.EvaluateAsync<string>("document.documentElement.dataset.player");

    /// <summary>Gives the window another size, as turning a device does, and waits until it is drawn.</summary>
    protected static Task ResizeAsync(IPage page, int width, int height) => Task.WhenAll(
        page.SetViewportSizeAsync(width, height),
        page.WaitForFunctionAsync(
            "([width, height]) => innerWidth === width && innerHeight === height && new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(() => done(true))))",
            new[] { width, height }));

    /// <summary>The player with its row, docked or in its column.</summary>
    protected static ILocator PlayerBox(IPage page) => page.Locator(".video-column");

    protected static ILocator RowOf(IPage page, string title) => Rows(page).Filter(new() { HasText = title });

    /// <summary>Goes to another gist as one does in this layout: from the list beside it, from the strip, or over the page with the list.</summary>
    protected static async Task ChooseAsync(IPage page, string screen, string title)
    {
        if (Screens.Named(screen).Layout == "phone")
        {
            await page.GetByRole(AriaRole.Link, new() { Name = "Library" }).First.ClickAsync();
        }

        await (screen == Screens.Tablet ? page.Locator(".strip-item").GetByRole(AriaRole.Link, new() { Name = title }) : RowOf(page, title).GetByRole(AriaRole.Link)).ClickAsync();
        await Expect(Title(page)).ToHaveTextAsync(title);
    }

    /// <summary>Waits until the player plays this video, from no earlier than the second given and at most a few seconds after it.</summary>
    protected static async Task PlaysAsync(IPage page, string video, double from)
    {
        var seen = "nothing";
        await UntilAsync(
            async () =>
            {
                if (StandIn.FrameIn(page) is not { } frame)
                {
                    return false;
                }

                try
                {
                    var (state, time, name) = (await StandIn.StateAsync(page), await StandIn.TimeAsync(page), await StandIn.VideoAsync(page));
                    seen = $"{name} in state {state} at {time:F1}";
                    return state == 1 && name == video && time >= from && time < from + 5;
                }
                catch (PlaywrightException) when (frame.IsDetached || StandIn.FrameIn(page) is null || seen == "nothing")
                {
                    return false; // it is still being loaded
                }
            },
            () => $"{video} played from {from}: {seen}");
    }

    /// <summary>Lets some time go by in which something wrong would have happened.</summary>
    protected static Task AWhileAsync(IPage page, int milliseconds = 600) => page.WaitForTimeoutAsync(milliseconds);

    /// <summary>Where these stand on the screen, to the pixel.</summary>
    protected static Task<string[]> PlacesAsync(IPage page, params string[] selectors) => page.EvaluateAsync<string[]>(
        """
        selectors => selectors.map((selector) => {
          const box = document.querySelector(selector)?.getBoundingClientRect()
          return `${selector} ${box ? [box.left, box.top, box.width, box.height].map((n) => Math.round(n)).join(' ') : 'is not there'}`
        })
        """,
        selectors);

    /// <summary>Where something is on the screen, once it has not moved for ten frames.</summary>
    protected static async Task<(double Top, double Bottom)> RestsAsync(ILocator block)
    {
        await block.EvaluateAsync(
            """
            async (block) => {
              let [last, calm] = [NaN, 0]
              for (let n = 0; n < 200 && calm < 10; n++) {
                await new Promise((done) => requestAnimationFrame(done))
                const { top } = block.getBoundingClientRect()
                calm = Math.abs(top - last) < 0.5 ? calm + 1 : 0
                last = top
              }
            }
            """);
        var box = (await block.BoundingBoxAsync())!;
        return (box.Y, box.Y + box.Height);
    }

    protected async Task IsWatchedAsync(string id) => await UntilAsync(async () => (await Api.GetItemAsync(id, Ct)).Watched, "the video was marked as watched");

    /// <summary>Counts the tabs that are opened from now on.</summary>
    protected static Func<int> CountTabs(IPage page)
    {
        var tabs = 0;
        page.Context.Page += (_, _) => Interlocked.Increment(ref tabs);
        return () => tabs;
    }

    protected static Regex At(string video, int second) => new($"{Regex.Escape($"https://www.youtube.com/watch?v={video}")}{(second == 0 ? "$" : $"&t={second}s$")}");
}
