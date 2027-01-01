using Microsoft.Playwright;
using Winnow.E2E.Tests.Interface;

namespace Winnow.E2E.Tests.Player;

/// <summary>
/// The stand-in says what was recorded from the real player (specs/006-video-player/contracts/player.md). All other tests with a video are
/// only as right as this one.
/// </summary>
public sealed class StandInTests : InterfaceTest
{
    public StandInTests() => Player = new StandIn();

    /// <summary>Puts it into a page of its own, asks to be told everything, and writes down what it says: event, state and time.</summary>
    private async Task<IPage> LoadAsync(string engine, string video = "first")
    {
        var page = await OpenAsync(engine, Screens.Laptop);
        await page.EvaluateAsync(
            """
            ([server, video]) => {
              const frame = document.createElement('iframe')
              frame.src = `${server}/embed/${video}?enablejsapi=1&autoplay=1&start=30&origin=${location.origin}`
              const say = (message) => frame.contentWindow.postMessage(JSON.stringify({ ...message, id: 1, channel: 'widget' }), server)
              window.command = (func, ...args) => say({ event: 'command', func, args })
              window.heard = []
              addEventListener('message', ({ data, origin }) => {
                if (origin !== server) return
                const { event, info } = JSON.parse(data)
                if (event === 'initialDelivery') for (const name of ['onStateChange', 'onError', 'onAutoplayBlocked']) command('addEventListener', name)
                const named = info?.videoData ? ` ${info.videoData.video_id}` : ''
                heard.push(typeof info === 'object' && info ? `${event} ${info.playerState ?? '-'} ${Math.round(info.currentTime ?? -1)}${named}` : `${event} ${info ?? ''}`.trim())
              })
              frame.addEventListener('load', () => say({ event: 'listening' }))
              document.body.append(frame)
            }
            """,
            new[] { StandIn.Server, video });
        return page;
    }

    private static Task<string[]> HeardAsync(IPage page) => page.EvaluateAsync<string[]>("() => heard.splice(0)");

    private static Task SayAsync(IPage page, string command) => page.EvaluateAsync($"() => {command}");

    private static Task HearsAsync(IPage page, string what) => page.WaitForFunctionAsync("what => heard.includes(what)", what);

    /// <summary>Waits for it, and takes what was said up to it. While it plays, it says the time four times a second, also until one has read this.</summary>
    private static async Task<string[]> HeardUntilAsync(IPage page, string what)
    {
        await HearsAsync(page, what);
        return await page.EvaluateAsync<string[]>("what => heard.splice(0, heard.indexOf(what) + 1)", what);
    }

    [Theory]
    [EveryEngine]
    public async Task It_starts_jumps_changes_the_video_pauses_and_stops_as_the_real_one(string engine)
    {
        var page = await LoadAsync(engine);
        Assert.Equal(
            ["initialDelivery -1 0 first", "onReady", "infoDelivery -1 30 first", "onStateChange -1", "infoDelivery 3 30 first", "onStateChange 3", "infoDelivery 1 30 first", "onStateChange 1"],
            await HeardUntilAsync(page, "onStateChange 1"));
        await HearsAsync(page, "infoDelivery - 31"); // it goes on, and says so without the name

        await HeardAsync(page);
        await SayAsync(page, "command('seekTo', 70, true)");
        var jump = await HeardUntilAsync(page, "onStateChange 1");
        Assert.Matches("^infoDelivery - 3[1-9]$", jump[^5]); // once more the old time
        Assert.Equal(["infoDelivery 3 70 first", "onStateChange 3", "infoDelivery 1 70 first", "onStateChange 1"], jump[^4..]);

        await SayAsync(page, "command('loadVideoById', { videoId: 'second', startSeconds: 12 })");
        var other = (await HeardUntilAsync(page, "onStateChange 1")).SkipWhile(h => !h.EndsWith("second", StringComparison.Ordinal)).ToList();
        Assert.Equal("infoDelivery -1 0 second", other[0]);
        Assert.Contains("infoDelivery 2 0 second", other);
        Assert.Equal(["infoDelivery 3 12 second", "onStateChange 3", "infoDelivery 1 12 second", "onStateChange 1"], other[^4..]);

        await SayAsync(page, "command('pauseVideo')");
        await HearsAsync(page, "onStateChange 2");
        await HeardAsync(page);
        await page.WaitForTimeoutAsync(600);
        Assert.Empty(await HeardAsync(page)); // while it is paused it says nothing at all

        await SayAsync(page, "command('stopVideo')");
        await HearsAsync(page, "onStateChange 5");
        Assert.Equal(["infoDelivery -1 0 second", "onStateChange -1", "infoDelivery 5 0 second", "onStateChange 5"], await HeardAsync(page));
        Assert.Equal(["seekTo 70 true", "loadVideoById second 12", "pauseVideo", "stopVideo"], await StandIn.CommandsAsync(page));
        Assert.Single(Player!.Loads);
    }

    [Theory]
    [EveryEngine]
    public async Task It_names_a_video_before_it_refuses_it_and_plays_another_one_afterwards(string engine)
    {
        Player!.Refuses("first");
        var page = await LoadAsync(engine);

        await HearsAsync(page, "onError 150");
        var heard = await HeardAsync(page);
        Assert.Equal("initialDelivery -1 0 first", heard[0]);
        Assert.DoesNotContain("onStateChange 1", heard);

        await SayAsync(page, "command('loadVideoById', { videoId: 'second', startSeconds: 40 })");
        await HearsAsync(page, "infoDelivery 1 40 second");
    }

    [Theory]
    [EveryEngine]
    public async Task It_waits_for_a_press_where_the_browser_wants_one(string engine)
    {
        Player!.Block = "told";
        var page = await LoadAsync(engine);
        await HearsAsync(page, "onAutoplayBlocked");
        Assert.DoesNotContain("onStateChange 1", await HeardAsync(page));

        await StandIn.FrameIn(page)!.GetByRole(AriaRole.Button, new() { Name = "Play" }).ClickAsync();
        await HearsAsync(page, "onStateChange 1");
    }

    [Theory]
    [EveryEngine]
    public async Task It_can_say_nothing_for_a_while_and_play_on(string engine)
    {
        var page = await LoadAsync(engine);
        await HearsAsync(page, "infoDelivery - 31");
        await StandIn.DoAsync(page, "beSilent(1.5)");
        await HeardAsync(page);

        await page.WaitForTimeoutAsync(800);
        Assert.Empty(await HeardAsync(page));

        await page.WaitForFunctionAsync("() => heard.length > 0");
        Assert.Matches("^infoDelivery - 3[2-9]$", (await HeardAsync(page))[0]);
        Assert.Single(await StandIn.PlayedAsync(page));
    }

    [Theory]
    [EveryEngine]
    public async Task It_can_take_long_for_a_jump_and_says_meanwhile_where_it_was(string engine)
    {
        var page = await LoadAsync(engine);
        await HearsAsync(page, "infoDelivery - 31");
        await StandIn.DoAsync(page, "jumpsTake(1)");
        await HeardAsync(page);

        await SayAsync(page, "command('seekTo', 70, true)");
        await SayAsync(page, "command('playVideo')");
        await HearsAsync(page, "infoDelivery 1 70 first");

        var heard = await HeardAsync(page);
        var old = heard.TakeWhile(h => h.StartsWith("infoDelivery - 3", StringComparison.Ordinal)).ToList();
        Assert.True(old.Count >= 3, string.Join(", ", heard));
        Assert.Single(old.Distinct()); // it stands still there
        Assert.Equal("infoDelivery 3 70 first", heard[old.Count]);
    }

    [Theory]
    [EveryEngine]
    public async Task It_knows_which_stretches_it_has_played(string engine)
    {
        var page = await LoadAsync(engine);
        await HearsAsync(page, "infoDelivery - 31");
        await StandIn.DoAsync(page, "pause()");
        await StandIn.DoAsync(page, "play()");
        await StandIn.DoAsync(page, "speed(2)");
        await StandIn.DoAsync(page, "standStill(true)");
        await StandIn.DoAsync(page, "move(200)");
        await HearsAsync(page, "infoDelivery 1 200 first");
        await StandIn.DoAsync(page, "standStill(false)");
        await PlaysPastAsync(202);
        await StandIn.DoAsync(page, "move(90)");
        await HeardAsync(page);
        await PlaysPastAsync(91);

        var played = await StandIn.PlayedAsync(page);

        Assert.Equal([30, 200, 90], played.Select(stretch => Math.Round(stretch.From)));
        Assert.InRange(played[0].To, 30.5, 35);
        Assert.InRange(played[1].To, 201.5, 210);
        Assert.InRange(played[2].To, 90.5, 100);

        // At this speed a slow computer may leave out a second.
        Task PlaysPastAsync(int second) => page.WaitForFunctionAsync(
            "second => heard.some((h) => { const time = Number(h.match(/^infoDelivery - (\\d+)$/)?.[1]); return time >= second && time < second + 8 })", second);
    }
}
