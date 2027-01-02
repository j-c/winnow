using System.Collections.Concurrent;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>US6: what was really played in Winnow is marked as watched, and what was not is not (FR-027 to FR-030, SC-008).</summary>
public sealed class US6_WatchedTests : PlayerTest
{
    private static ILocator Suggestion(IPage page) => Gist(page).GetByRole(AriaRole.Region, new() { Name = "Suggestion" });

    private async Task IsNotWatchedAsync(string id) => Assert.False((await Api.GetItemAsync(id, Ct)).Watched);

    /// <summary>
    /// Lets the video run until it has played for so long, and pauses it. The stand-in's own clock says how long that was, because a busy
    /// computer is late.
    /// </summary>
    private static async Task<double> PlayForAsync(IPage page, double seconds)
    {
        var from = await StandIn.TimeAsync(page);
        await StandIn.DoAsync(page, "play()");
        await UntilAsync(async () => await StandIn.TimeAsync(page) >= from + seconds, "it had played that long");
        await StandIn.DoAsync(page, "pause()");
        return await StandIn.TimeAsync(page) - from;
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US6_S1_S6_After_more_than_three_seconds_it_is_marked_and_nothing_else_changes(string engine, string screen)
    {
        var id = await SeedAsync();
        await Api.RateAsync(id, "skip", Ct);
        var before = (await Api.GetItemAsync(id, Ct)).Gist!;
        Assert.False(before.Rating!.Watched);
        var page = await OpenGistAsync(engine, screen, id);
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skip");

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await IsWatchedAsync(id);

        Assert.True(await StandIn.TimeAsync(page) > 203, "It was marked too early.");
        await PlaysAsync(page, First, 203); // and it plays on, without a word or a question
        await Expect(page.Locator("dialog[open], .gist [role=alert]")).ToHaveCountAsync(0);
        await Expect(Messages(page)).ToHaveTextAsync(string.Empty);
        var after = (await Api.GetItemAsync(id, Ct)).Gist!;
        Assert.True(after.Rating!.Watched);
        Assert.Equal((before.Rating.Verdict, before.Suggestion!.Id), (after.Rating.Verdict, after.Suggestion!.Id));
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skip");

        await page.GotoAsync("/settings/ratings"); // spec 010: the ratings are a group of the settings
        await Expect(page.Locator(".rated").First).ToContainTextAsync("Watched");
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S2_S3_What_was_hardly_played_is_not_marked_and_only_playing_counts(string engine)
    {
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);
        await StandIn.DoAsync(page, "pause()");
        var played = await StandIn.TimeAsync(page) - 200;

        // A pause, a jump of a minute, and a video that stands still as while an advertisement runs
        await AWhileAsync(page, 3_500);
        await StandIn.DoAsync(page, "move(260)");
        await StandIn.DoAsync(page, "standStill(true)");
        await StandIn.DoAsync(page, "play()");
        await AWhileAsync(page, 3_500);
        await StandIn.DoAsync(page, "pause()");
        await StandIn.DoAsync(page, "standStill(false)");
        played += await PlayForAsync(page, 0.5);
        await AWhileAsync(page, 500);
        Assert.True(played < 3, $"The computer was too slow for this test: it had played for {played} seconds.");
        await IsNotWatchedAsync(id);

        await ClosePlayer(page).ClickAsync();
        await AWhileAsync(page, 500);
        await IsNotWatchedAsync(id);

        // Each opening begins anew, and then the pieces are added up.
        await Time(KeyPoints(page), "6:40").ClickAsync();
        await PlaysAsync(page, First, 400);
        await StandIn.DoAsync(page, "pause()");
        await StandIn.DoAsync(page, "move(500)");
        await PlayForAsync(page, 3.6);
        await IsWatchedAsync(id);
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S4_On_YouTube_it_counts_at_once(string engine)
    {
        App.WithSetting("Winnow:WatchedAfterSeconds", "3600");
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);
        await AWhileAsync(page, 3_500);
        await IsNotWatchedAsync(id); // the number of seconds is another one here

        await page.Context.RunAndWaitForPageAsync(() => WatchOnYouTube(page).ClickAsync());

        await IsWatchedAsync(id);
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S5_Another_number_of_seconds_counts(string engine)
    {
        App.WithSetting("Winnow:WatchedAfterSeconds", "0");
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);
        await PlayForAsync(page, 0.5);

        await IsWatchedAsync(id);
        Assert.True(await StandIn.TimeAsync(page) < 203, "The computer was too slow for this test.");
    }

    /// <summary>FR-029: as when the video is opened on YouTube without a connection.</summary>
    [Theory]
    [EveryEngine]
    public async Task A_mark_that_cannot_be_saved_is_shown_and_tried_again(string engine)
    {
        Expected.AddRange(["Failed to load resource", "due to access control checks", "ERR_FAILED"]);
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await page.RouteAsync("**/api/v1/items/*/watched", route => route.AbortAsync());

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 203); // only then it counts as watched, however long the video took to start
        await Expect(Suggestion(page).GetByRole(AriaRole.Alert)).ToContainTextAsync("Not saved.");
        await PlaysAsync(page, First, 203); // which is no reason to stop
        await IsNotWatchedAsync(id);

        await page.UnrouteAllAsync();
        await Button(Suggestion(page), "Try again").ClickAsync();
        await IsWatchedAsync(id);
        await Expect(Suggestion(page).GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
    }

    /// <summary>FR-030: Winnow is told that it was watched, and nothing more.</summary>
    [Theory]
    [EveryEngine]
    public async Task Nobody_is_told_how_much_was_played_or_where(string engine)
    {
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await Expect(page.Locator(".transcript li").First).ToBeVisibleAsync();
        ConcurrentQueue<string> told = [];
        page.Request += (_, request) =>
        {
            if (request.Method != "GET" || request.Url.StartsWith(Address, StringComparison.Ordinal))
            {
                told.Enqueue($"{request.Method} {request.Url.Replace(Address, string.Empty, StringComparison.Ordinal)} {request.PostData}".Trim());
            }
        };

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await IsWatchedAsync(id);
        await StandIn.DoAsync(page, "move(420)");
        await AWhileAsync(page, 1_500);
        await ClosePlayer(page).ClickAsync();
        await AWhileAsync(page);

        Assert.Equal([$"PUT /api/v1/items/{id}/watched"], told.Where(t => !t.StartsWith("GET ", StringComparison.Ordinal)));
        Assert.All(told, t => Assert.DoesNotMatch("[?&#]|20[0-9]|42[0-9]", t.Replace(id, "ID", StringComparison.Ordinal)));
    }
}
