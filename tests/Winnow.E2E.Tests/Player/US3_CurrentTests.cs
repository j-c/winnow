using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>US3: which key point the video is at. It says so in words, and it is right within a second (FR-017, FR-018, SC-003).</summary>
public sealed class US3_CurrentTests : PlayerTest
{
    private static ILocator Words(IPage page) => Current(page).Locator(".now-words");

    /// <summary>SC-003: half a second early at most, and a second late.</summary>
    private static async Task WasInTimeAsync(IPage page, double second) =>
        Assert.InRange(await StandIn.TimeAsync(page), second - 0.6, second + 1);

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US3_S1_S9_The_key_point_that_the_video_comes_to_says_so_and_the_one_before_no_longer(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync());
        await Expect(Current(page)).ToHaveCountAsync(0);

        await Entries(page).Nth(4).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "2:45");
        await Expect(Words(page)).ToHaveTextAsync("Now playing");

        await StandIn.DoAsync(page, "move(198.5)"); // and then it runs into the next one, which is a key point
        await IsCurrentAsync(page, "3:20");
        await WasInTimeAsync(page, 200);
        await Expect(Current(page)).ToContainTextAsync("Second point");
        await Expect(page.Locator(".now-words")).ToHaveCountAsync(1);

        await StandIn.DoAsync(page, "move(203.5)"); // the one after that is a marked part of what watching adds
        await IsCurrentAsync(page, "3:25");
        await WasInTimeAsync(page, 205);
        await Expect(Current(page)).ToContainTextAsync("Something to see, number 5");

        // Only the list under "Key points" follows, and nobody is told: whoever listens to the video would be interrupted by it.
        await OpenAboutAsync(page);
        await Expect(About(page).Locator("[aria-current]")).ToHaveCountAsync(0);
        await Expect(Messages(page)).ToHaveTextAsync(string.Empty);
    }

    /// <summary>FR-018: neither the colours nor the words move anything.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task The_highlight_moves_no_text(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongAsync());
        await Entries(page).First.Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "0:00");
        var before = await InTheGistAsync();

        await StandIn.DoAsync(page, "move(46)");
        await IsCurrentAsync(page, "0:45");
        Assert.Equal(before, await InTheGistAsync());

        await StandIn.DoAsync(page, "pause()");
        await Expect(Words(page)).ToHaveTextAsync("Paused");
        Assert.Equal(before, await InTheGistAsync());

        // Where each text and time stands in the gist, however far that is scrolled.
        Task<string> InTheGistAsync() => page.EvaluateAsync<string>(
            """
            () => {
              const top = document.querySelector('.gist').getBoundingClientRect().top
              return JSON.stringify([...document.querySelectorAll('.moment-text, .moment .time, .gist-end')].map((e) => {
                const box = e.getBoundingClientRect()
                return [Math.round(box.left), Math.round(box.top - top), Math.round(box.width)]
              }))
            }
            """);
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S6_Before_the_first_key_point_there_is_none(string engine)
    {
        App.Captions.For(First, Captions("Rye at home"));
        App.Llm.Returns(new GistOutput("A gist.", [new("Point one", 30, null), new("Point two", 200, null), new("Point three", 400, null)], "Anyone.", []));
        var id = await Api.SubmitLinkAsync("https://youtu.be/" + First, Ct).ItemIdAsync();
        var page = await OpenGistAsync(engine, Screens.Phone, id);
        await Expect(Entries(page)).ToHaveCountAsync(3);

        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await AWhileAsync(page, 1_000);
        await Expect(Current(page)).ToHaveCountAsync(0);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);

        await StandIn.DoAsync(page, "move(28.5)");
        await IsCurrentAsync(page, "0:30");
        await WasInTimeAsync(page, 30);
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S7_It_follows_the_players_own_controls_forwards_and_backwards(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedLongAsync());
        await Entries(page).First.Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "0:00");

        foreach (var (second, time) in new[] { (410, "6:45"), (50, "0:45"), (201, "3:20"), (599, "8:05"), (3, "0:00") })
        {
            await StandIn.DoAsync(page, $"move({second})");
            await IsCurrentAsync(page, time);
            Assert.InRange(await StandIn.TimeAsync(page), second, second + 1.2);
        }
    }

    [Theory]
    [EveryEngine("closed")]
    [EveryEngine("ended")]
    public async Task US3_S8_Paused_it_stays_and_without_a_player_there_is_none(string engine, string how)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedLongAsync());
        await Entries(page).Nth(3).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "2:05");

        await StandIn.DoAsync(page, "pause()");
        await Expect(Words(page)).ToHaveTextAsync("Paused");
        await AWhileAsync(page);
        await IsCurrentAsync(page, "2:05");

        await StandIn.DoAsync(page, "play()");
        await Expect(Words(page)).ToHaveTextAsync("Now playing");

        await (how == "ended" ? StandIn.DoAsync(page, "end()") : ClosePlayer(page).ClickAsync());
        await Expect(Current(page)).ToHaveCountAsync(0);
        await Expect(page.Locator(".now-words")).ToHaveCountAsync(0);
    }

    /// <summary>As long as the browser wants a press in the player, and while an advertisement runs, no key point is being said.</summary>
    [Theory]
    [EveryEngine("a press is missing")]
    [EveryEngine("an advertisement")]
    public async Task Nothing_is_current_before_the_video_itself_goes_on(string engine, string why)
    {
        Player.Block = why == "a press is missing" ? "told" : null;
        Player.StandsStill = why == "an advertisement";
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedLongAsync());
        await Entries(page).Nth(3).Locator(".time").ClickAsync();
        await UntilAsync(async () => StandIn.FrameIn(page) is not null && await StandIn.StateAsync(page) == (why == "an advertisement" ? 1 : -1), "the player was there");

        await AWhileAsync(page, 1_500);
        await Expect(Current(page)).ToHaveCountAsync(0);

        await (why == "an advertisement"
            ? StandIn.DoAsync(page, "standStill(false)")
            : page.FrameLocator("iframe").GetByRole(AriaRole.Button, new() { Name = "Play" }).ClickAsync());
        await IsCurrentAsync(page, "2:05");
    }
}
