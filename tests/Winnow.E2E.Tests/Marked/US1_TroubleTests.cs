using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US1: a player that is late, slow or not allowed to play (spec, Edge Cases), and what is kept of it all (FR-025).</summary>
public sealed class US1_TroubleTests : MarkedTest
{
    [Theory]
    [EveryEngine]
    public async Task A_page_that_learns_it_late_goes_on_with_the_next_one(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedThreeAsync());
        await PlayMarkedAsync(page, Three[0]);

        await MoveAsync(page, 126);
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", new Regex("&t=12[6-8]s$")); // the page knows where it is
        await StandIn.DoAsync(page, "beSilent(5)");

        await BeginsAsync(page, Three[1]);
        Assert.Equal(["seekTo 200 true"], await JumpsAsync(page));
        await ToTheEndOfAsync(page, Three[2]);
        await HasEndedAsync(page); // so the marked points are still chosen
    }

    /// <summary>A part of three seconds, and nothing is said from its beginning until after its end.</summary>
    [Theory]
    [EveryEngine]
    public async Task A_page_that_learns_nothing_of_a_whole_part_goes_on_with_the_next_one(string engine)
    {
        StartApp();
        var id = await App.SeedGistAsync(
            First, "Rye at home",
            additions: [new(100, "A look at the oven", AdditionKind.Substance), new(103, "A word from the sponsor", AdditionKind.Filler)],
            verdict: "skim", marks: ["K1", "A1", "K3"], cancellationToken: Ct);
        Part[] parts = [new("0:00", 0, 100), new("1:40", 100, 103), Last];
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await PlayMarkedAsync(page, parts[0]);

        await StandIn.DoAsync(page, "beSilent(6)");
        await Time(KeyPoints(page), "1:40").ClickAsync();

        await BeginsAsync(page, Last);
        Assert.Equal(["seekTo 100 true", "seekTo 400 true"], await JumpsAsync(page));
    }

    [Theory]
    [EveryEngine]
    public async Task A_player_that_takes_long_to_get_there_skips_none(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedThreeAsync());
        await PlayMarkedAsync(page, Three[0]);
        await MoveAsync(page, 128);
        await StandIn.DoAsync(page, "jumpsTake(5)");

        await IsCurrentAsync(page, "3:20"); // the player is on its way there, and still says 2:10
        await AWhileAsync(page, 4_000);
        Assert.InRange(await StandIn.TimeAsync(page), 130, 131.5);
        await IsCurrentAsync(page, "3:20");

        await BeginsAsync(page, Three[1]);
        Assert.Equal(["seekTo 200 true"], await JumpsAsync(page));
        await HasPlayedOnlyAsync(page, Three[0], Three[1]);
    }

    [Theory]
    [EveryEngine]
    public async Task While_the_video_stands_still_as_for_an_advertisement_the_part_is_not_over(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedThreeAsync());
        await PlayMarkedAsync(page, Three[0]);
        await MoveAsync(page, 128);
        await StandIn.DoAsync(page, "standStill(true)");

        await AWhileAsync(page, 4_000);
        Assert.Empty(await JumpsAsync(page));
        await IsCurrentAsync(page, "1:40");

        await StandIn.DoAsync(page, "standStill(false)");
        await BeginsAsync(page, Three[1]);
    }

    [Theory]
    [EveryEngine]
    public async Task At_double_speed_a_part_ends_at_the_same_moment(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedThreeAsync());
        await PlayMarkedAsync(page, Three[0]);
        await StandIn.DoAsync(page, "speed(2)");

        await StandIn.DoAsync(page, "move(127)");
        await BeginsAsync(page, Three[1]);

        var before = (await StandIn.PlayedAsync(page)).Last(stretch => stretch.From < 200);
        Assert.InRange(before.To, 129.5, 132); // a second of the clock
    }

    [Theory]
    [EveryEngine]
    public async Task After_a_press_that_the_browser_wants_it_begins_with_the_first_one(string engine)
    {
        Player.Block = "told";
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedThreeAsync());
        await PlayMarked(page).ClickAsync();
        await Expect(page.GetByText("Press play in the player.")).ToBeVisibleAsync();

        await page.FrameLocator("iframe").GetByRole(AriaRole.Button, new() { Name = "Play" }).ClickAsync();

        await BeginsAsync(page, Three[0]);
        await ToTheEndOfAsync(page, Three[0]);
        await BeginsAsync(page, Three[1]);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task What_YouTube_refuses_is_offered_there_at_the_first_one(string engine, string screen)
    {
        Player.Refuses(First);
        var page = await OpenGistAsync(engine, screen, await SeedThreeAsync());

        await PlayMarked(page).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("YouTube does not play this video here.");
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", At(First, 100));

        await ClosePlayer(page).ClickAsync();
        await Expect(page.Locator(".video-screen img:visible")).ToHaveCountAsync(1);
        await Expect(PlayVideo(page)).ToHaveCountAsync(0);
        await Expect(PlayMarked(page)).ToHaveCountAsync(0);
        await Expect(WatchOnYouTube(page)).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);
    }

    /// <summary>FR-025: it counts as watched like the whole video, and Winnow is told nothing else.</summary>
    [Theory]
    [EveryEngine]
    public async Task It_counts_as_watched_and_nothing_else_is_kept(string engine)
    {
        var id = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        var told = new ConcurrentQueue<string>();
        page.Request += (_, request) =>
        {
            if (request.Url.StartsWith(Address, StringComparison.Ordinal) && request.Method != "GET")
            {
                told.Enqueue($"{request.Method} {new Uri(request.Url).PathAndQuery} {request.PostData}".Trim());
            }
        };

        await PlayMarkedAsync(page, Three[0]);
        Assert.False((await Api.GetItemAsync(id, Ct)).Watched);
        await IsWatchedAsync(id);
        await ToTheEndOfAsync(page, Three[0]);
        await BeginsAsync(page, Three[1]);
        await ToTheEndOfAsync(page, Three[2]);
        await HasEndedAsync(page);

        var request = Assert.Single(told);
        Assert.EndsWith($"/items/{id}/watched", request.Split(' ')[1], StringComparison.Ordinal);
        Assert.DoesNotMatch("100|200|230|mark|part", request.Replace(id, string.Empty, StringComparison.Ordinal));
    }
}
