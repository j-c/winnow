using Microsoft.Playwright;
using Winnow.E2E.Tests.Player;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US2: what plays can be seen and changed at the player, and Winnow never moves the video away from what was pressed last.</summary>
public sealed class US2_SwitchTests : MarkedTest
{
    /// <summary>The whole video, from this second on.</summary>
    private async Task<IPage> PlayWholeAsync(string engine, string screen, double from)
    {
        var page = await OpenGistAsync(engine, screen, await SeedThreeAsync());
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await IsWholeVideoAsync(page);
        await MoveAsync(page, from);
        return page;
    }

    private async Task<IPage> PlayThreeAsync(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedThreeAsync());
        await PlayMarkedAsync(page, Three[0]);
        await IsPartAsync(page, 1);
        return page;
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S1_One_sees_which_one_plays(string engine, string screen)
    {
        var page = await PlayThreeAsync(engine, screen);
        await Expect(Choice(page).GetByRole(AriaRole.Button)).ToHaveCountAsync(2);
        await Expect(WholeVideo(page)).ToHaveAttributeAsync("aria-pressed", "false");

        await ToTheEndOfAsync(page, Three[0]);
        await IsPartAsync(page, 2);
        await ToTheEndOfAsync(page, Three[1]);
        await IsPartAsync(page, 3);
        await ToTheEndOfAsync(page, Three[2]);

        await HasEndedAsync(page);
        await Expect(Choice(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S2_S11_The_whole_video_goes_on_past_the_end_of_the_part(string engine, string screen)
    {
        var page = await PlayThreeAsync(engine, screen);
        var before = await StandIn.CommandsAsync(page);
        await Expect(Next(page)).ToBeVisibleAsync();

        await WholeVideo(page).ClickAsync();

        await IsWholeVideoAsync(page);
        await Expect(WholeVideo(page)).ToBeFocusedAsync();
        await Expect(MarkedPoints(page)).ToHaveAccessibleNameAsync("Marked points");
        await Expect(Next(page)).ToHaveCountAsync(0);
        await Expect(Previous(page)).ToHaveCountAsync(0);
        await ToTheEndOfAsync(page, Three[0]);
        await PlaysAsync(page, First, 131);
        await IsWholeVideoAsync(page);
        Assert.Equal(before, await StandIn.CommandsAsync(page));

        await WholeVideo(page).ClickAsync(); // that plays already
        await IsWholeVideoAsync(page);
        Assert.Equal(before, await StandIn.CommandsAsync(page));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S3_Within_a_part_the_marked_points_go_on_from_the_same_moment(string engine, string screen)
    {
        var page = await PlayWholeAsync(engine, screen, 110);
        var before = await StandIn.CommandsAsync(page);

        await MarkedPoints(page).ClickAsync();

        await IsPartAsync(page, 1);
        await Expect(Chosen(page)).ToBeFocusedAsync();
        await PlaysAsync(page, First, 110);
        Assert.Equal(before, await StandIn.CommandsAsync(page));
        await ToTheEndOfAsync(page, Three[0]);
        await BeginsAsync(page, Three[1]);
        await IsPartAsync(page, 2);
    }

    [Theory]
    [EveryEngine(Screens.Phone, 150, 2)]
    [EveryEngine(Screens.Laptop, 150, 2)]
    [EveryEngine(Screens.Laptop, 20, 1)]
    [EveryEngine(Screens.Laptop, 450, 1)]
    public async Task US2_S4_Outside_of_them_the_next_one_begins_or_else_the_first(string engine, string screen, int from, int part)
    {
        var page = await PlayWholeAsync(engine, screen, from);

        await MarkedPoints(page).ClickAsync();

        await BeginsAsync(page, Three[part - 1]);
        await IsPartAsync(page, part);
        await Expect(Chosen(page)).ToBeFocusedAsync();
        Assert.Single(await JumpsAsync(page));
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S5_The_time_of_another_marked_point_plays_that_one_and_then_those_after_it(string engine, string screen)
    {
        var page = await PlayThreeAsync(engine, screen);

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await BeginsAsync(page, Three[1]);
        await IsPartAsync(page, 2);

        await ToTheEndOfAsync(page, Three[1]);
        await BeginsAsync(page, Three[2]);
        await IsPartAsync(page, 3);
        await ToTheEndOfAsync(page, Three[2]);
        await HasEndedAsync(page);
    }

    /// <summary>SC-004.</summary>
    [Theory]
    [EveryEngine(Screens.Phone, "a time")]
    [EveryEngine(Screens.Laptop, "a time")]
    [EveryEngine(Screens.Phone, "the player's own controls")]
    [EveryEngine(Screens.Laptop, "the player's own controls")]
    public async Task US2_S6_Outside_of_the_marked_parts_the_whole_video_is_chosen_and_stays_so(string engine, string screen, string with)
    {
        var page = await PlayThreeAsync(engine, screen);

        await (with == "a time" ? Time(KeyPoints(page), "0:00").ClickAsync() : StandIn.DoAsync(page, "move(0)"));

        await PlaysAsync(page, First, 0);
        await IsWholeVideoAsync(page);
        var before = await StandIn.CommandsAsync(page);
        foreach (var part in Three) // through the end of each of them
        {
            await ToTheEndOfAsync(page, part);
            await PlaysAsync(page, First, part.End + 0.5);
        }

        await IsWholeVideoAsync(page);
        Assert.Equal(before, await StandIn.CommandsAsync(page));
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S6_The_players_own_controls_can_also_lead_to_another_part(string engine)
    {
        var page = await PlayThreeAsync(engine, Screens.Laptop);

        await MoveAsync(page, 215);
        await IsPartAsync(page, 2);
        await MoveAsync(page, 105);
        await IsPartAsync(page, 1);

        await ToTheEndOfAsync(page, Three[0]);
        await BeginsAsync(page, Three[1]);
        Assert.Equal(["seekTo 200 true"], await JumpsAsync(page));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S7_A_paused_video_stays_paused_unless_it_has_to_go_elsewhere(string engine, string screen)
    {
        var page = await PlayThreeAsync(engine, screen);
        await StandIn.DoAsync(page, "pause()");
        await Expect(Current(page)).ToContainTextAsync("Paused");
        var before = await StandIn.CommandsAsync(page);

        await WholeVideo(page).ClickAsync();
        await IsWholeVideoAsync(page);
        await MarkedPoints(page).ClickAsync();
        await IsPartAsync(page, 1);
        await WholeVideo(page).ClickAsync();
        await IsWholeVideoAsync(page);
        await AWhileAsync(page);
        Assert.Equal(before, await StandIn.CommandsAsync(page));
        Assert.Equal(2, await StandIn.StateAsync(page));

        await StandIn.DoAsync(page, "move(150)");
        await StandIn.DoAsync(page, "pause()");
        await Expect(Current(page)).ToContainTextAsync("Paused");
        await IsCurrentAsync(page, "1:40"); // the last one before that moment
        await MarkedPoints(page).ClickAsync();
        await BeginsAsync(page, Three[1]);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S9_Next_begins_the_next_one_and_has_nothing_to_do_in_the_last(string engine, string screen)
    {
        var page = await PlayThreeAsync(engine, screen);
        var place = (await Next(page).BoundingBoxAsync())!;

        await Next(page).ClickAsync();
        await BeginsAsync(page, Three[1]);
        await IsPartAsync(page, 2);
        await Expect(Next(page)).ToBeFocusedAsync();
        await Expect(Next(page)).Not.ToHaveAttributeAsync("aria-disabled", "true");

        await page.Keyboard.PressAsync("Enter");
        await BeginsAsync(page, Three[2]);
        await IsPartAsync(page, 3);
        await Expect(Next(page)).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(Next(page)).ToBeFocusedAsync();
        Assert.Equal((place.X, place.Y), ((await Next(page).BoundingBoxAsync())!.X, (await Next(page).BoundingBoxAsync())!.Y));

        var before = await StandIn.CommandsAsync(page);
        await page.Keyboard.PressAsync("Enter");
        await Next(page).ClickAsync(new() { Force = true }); // Playwright would wait until it can be pressed
        await AWhileAsync(page);
        await IsPartAsync(page, 3);
        await PlaysAsync(page, First, 230);
        Assert.Equal(before, await StandIn.CommandsAsync(page));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S10_Previous_begins_the_part_again_and_then_the_one_before(string engine, string screen)
    {
        var page = await PlayThreeAsync(engine, screen);
        await MoveAsync(page, 215);
        await IsPartAsync(page, 2);

        await Previous(page).ClickAsync();
        await BeginsAsync(page, Three[1]);
        await IsPartAsync(page, 2);
        await JustBegunAsync(Three[1]);
        await Previous(page).ClickAsync();
        await BeginsAsync(page, Three[0]);
        await IsPartAsync(page, 1);
        await JustBegunAsync(Three[0]);
        await Previous(page).ClickAsync();
        await BeginsAsync(page, Three[0]);

        await IsPartAsync(page, 1);
        await Expect(Previous(page)).ToBeFocusedAsync();
        Assert.Equal(["seekTo 200 true", "seekTo 100 true", "seekTo 100 true"], await JumpsAsync(page));

        // The three seconds are over sooner than one thinks on a slow computer.
        async Task JustBegunAsync(Part part)
        {
            await StandIn.DoAsync(page, $"move({part.Start + 1})");
            await StandIn.DoAsync(page, "pause()");
            await Expect(Current(page)).ToContainTextAsync("Paused");
        }
    }

    /// <summary>Both signs go away with the marked points, and the one that has the focus must not take it along.</summary>
    [Theory]
    [EveryEngine]
    public async Task US2_S11_The_focus_goes_to_the_switch_when_what_had_it_goes_away(string engine)
    {
        var page = await PlayThreeAsync(engine, Screens.Laptop);
        await Next(page).ClickAsync();
        await BeginsAsync(page, Three[1]);
        await Expect(Next(page)).ToBeFocusedAsync();

        await StandIn.DoAsync(page, "move(450)");

        await IsWholeVideoAsync(page);
        await Expect(WholeVideo(page)).ToBeFocusedAsync();
    }

    /// <summary>FR-011: nobody is surprised by a video that jumps because of what they chose for another one.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Every_opening_begins_with_the_whole_video_unless_its_button_says_otherwise(string engine, string screen)
    {
        await SeedThreeAsync(Second, "Another one");
        var page = await PlayThreeAsync(engine, screen);

        await ClosePlayer(page).ClickAsync();
        await Expect(PlayVideo(page)).ToBeFocusedAsync();
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await IsWholeVideoAsync(page);
        await MarkedPoints(page).ClickAsync();
        await BeginsAsync(page, Three[0]);

        await ChooseAsync(page, screen, "Another one");
        await Expect(ClosePlayer(page)).ToBeHiddenAsync();
        await Time(KeyPoints(page), "1:40").ClickAsync(); // also from the time of a marked point
        await PlaysAsync(page, Second, 100);
        await IsWholeVideoAsync(page);
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task A_gist_without_marks_has_no_switch(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedUnmarkedAsync(First));

        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);

        await Expect(Choice(page)).ToHaveCountAsync(0);
        await Expect(Next(page)).ToHaveCountAsync(0);
        await Expect(Previous(page)).ToHaveCountAsync(0);
        await Expect(PlayerBox(page).Locator(".video-row:visible")).ToHaveCountAsync(1);
        await Expect(PlayerBox(page).GetByText("Watch on YouTube")).ToBeVisibleAsync();
    }
}
