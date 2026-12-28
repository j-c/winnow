using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>US1: what each kind of press on a time does, "Watch on YouTube", and how playback ends.</summary>
public sealed class US1_TimesTests : PlayerTest
{
    [Theory]
    [EveryEngine]
    public async Task Times_say_that_they_play_and_lead_to_YouTube_all_the_same(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());
        await OpenAboutAsync(page);

        foreach (var (within, time, second) in new[] { (KeyPoints(page), "0:00", 0), (KeyPoints(page), "3:20", 200), (About(page), "5:00", 300), (page.Locator(".transcript"), "0:40", 40) })
        {
            var link = Time(within, time);
            await Expect(link).ToHaveTextAsync(time);
            await Expect(link).ToHaveAttributeAsync("target", "_blank");
            await Expect(link).ToHaveAttributeAsync("rel", "noopener noreferrer");
            Assert.EndsWith($"watch?v={First}&t={second}s", await link.GetAttributeAsync("href"), StringComparison.Ordinal);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S3_Enter_on_a_time_plays_it_and_leaves_the_focus_there(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());
        var tabs = CountTabs(page);

        await Time(KeyPoints(page), "3:20").PressAsync("Enter");
        await PlaysAsync(page, First, 200);
        await Expect(Time(KeyPoints(page), "3:20")).ToBeFocusedAsync();

        await Time(page.Locator(".transcript"), "0:40").PressAsync("Enter");
        await PlaysAsync(page, First, 40);
        await Expect(Time(page.Locator(".transcript"), "0:40")).ToBeFocusedAsync();
        Assert.Equal(0, tabs());
    }

    [Theory]
    [EveryEngine("middle button", "3:20")]
    [EveryEngine("Control", "3:20")]
    [EveryEngine("Meta", "3:20")]
    [EveryEngine("Shift", "3:20")]
    [EveryEngine("middle button", "0:40")]
    [EveryEngine("Control", "0:40")]
    public async Task US1_S6_Opened_in_another_way_a_time_leads_to_YouTube_and_the_player_pauses(string engine, string with, string time)
    {
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await Time(KeyPoints(page), "6:40").ClickAsync();
        await PlaysAsync(page, First, 400);
        var link = Time(time == "0:40" ? page.Locator(".transcript") : KeyPoints(page), time);

        // Which tab or window that is, is the browser's own matter, and not the same in each of them.
        await link.ClickAsync(with == "middle button" ? new() { Button = MouseButton.Middle } : new() { Modifiers = [Enum.Parse<KeyboardModifier>(with)] });

        await UntilAsync(async () => await StandIn.StateAsync(page) == 2, "the player paused");
        await IsWatchedAsync(id);
        await AWhileAsync(page, 300);
        Assert.InRange(await StandIn.TimeAsync(page), 400, 410); // it did not go there
        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S6_The_right_button_changes_nothing(string engine)
    {
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);

        await Time(KeyPoints(page), "3:20").ClickAsync(new() { Button = MouseButton.Right });
        await AWhileAsync(page, 300);

        Assert.Empty(Player.Loads);
        Assert.False((await Api.GetItemAsync(id, Ct)).Watched);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Watch_on_YouTube_leads_to_the_second_that_plays_and_the_player_pauses(string engine, string screen)
    {
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, screen, id);
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", At(First, 0));
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);
        await StandIn.DoAsync(page, "move(250)");
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", At(First, 252));

        var tab = await page.Context.RunAndWaitForPageAsync(() => WatchOnYouTube(page).ClickAsync());

        await tab.WaitForURLAsync(new System.Text.RegularExpressions.Regex($@"watch\?v={First}&t=25\ds$"));
        Assert.True(await tab.EvaluateAsync<bool>("window.opener === null"), "YouTube's page has a hold on Winnow's.");
        await UntilAsync(async () => await StandIn.StateAsync(page) == 2, "the player paused");
        await IsWatchedAsync(id);

        await page.BringToFrontAsync();
        await ClosePlayer(page).ClickAsync();
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", At(First, 0));
    }

    [Theory]
    [EveryEngine]
    public async Task Watch_on_YouTube_leads_to_the_moment_asked_for_before_anything_plays(string engine)
    {
        Player.IsSilent = true;
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", At(First, 200));

        await Time(KeyPoints(page), "6:40").ClickAsync();
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", At(First, 400));
    }

    [Theory]
    [EveryEngine("in the player")]
    [EveryEngine("elsewhere")]
    public async Task US1_S7_At_the_end_the_picture_is_back(string engine, string focus)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());
        var time = Time(KeyPoints(page), "3:20");
        await time.ClickAsync();
        await PlaysAsync(page, First, 200);
        if (focus == "in the player")
        {
            await Frame(page).FocusAsync();
        }

        await StandIn.DoAsync(page, "end()");

        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await Expect(ClosePlayer(page)).ToBeHiddenAsync();
        await Expect(focus == "elsewhere" ? time : PlayVideo(page)).ToBeFocusedAsync();
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Close_player_ends_playback_and_the_picture_is_back_with_the_focus(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedAsync());
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        var box = (await ClosePlayer(page).BoundingBoxAsync())!;
        Assert.True(box is { Width: >= 44, Height: >= 44 }, $"\"Close player\" is {box.Width} x {box.Height}.");

        await ClosePlayer(page).ClickAsync();

        await Expect(PlayVideo(page)).ToBeFocusedAsync();
        await Expect(Frame(page)).ToBeHiddenAsync();
        await UntilAsync(async () => await StandIn.StateAsync(page) == 5, "the player stopped");
        await AWhileAsync(page);
        Assert.Equal(5, await StandIn.StateAsync(page));
    }
}
