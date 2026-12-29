using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US2: what plays outlasts everything that is not a choice of the owner: another window, a failure, and other marks.</summary>
public sealed class US2_ChangesTests : MarkedTest
{
    /// <summary>A size of the window for each way to stand, in all four layouts.</summary>
    private static readonly (int Width, int Height, string Place)[] EachPlace =
        [(1440, 900, "column"), (820, 900, "column"), (360, 740, "docked"), (640, 400, "beside"), (360, 400, "above"), (2560, 1000, "column")];

    [Theory]
    [EveryEngine(true, true)]
    [EveryEngine(true, false)]
    [EveryEngine(false, true)]
    [EveryEngine(false, false)]
    public async Task US2_S8_Through_every_layout_and_back_the_same_plays(string engine, bool isMarked, bool isPlaying)
    {
        var page = await OpenAsync(engine, Screens.Window(1440, "desktop"), $"/items/{await SeedThreeAsync()}");
        await PlayMarkedAsync(page, Three[0]);
        await Next(page).ClickAsync();
        await BeginsAsync(page, Three[1]);
        if (!isMarked)
        {
            await WholeVideo(page).ClickAsync();
            await IsWholeVideoAsync(page);
        }

        if (!isPlaying)
        {
            await StandIn.DoAsync(page, "pause()");
            await Expect(Current(page)).ToContainTextAsync("Paused");
        }

        var commands = await StandIn.CommandsAsync(page);
        foreach (var (width, height, place) in EachPlace.Concat(EachPlace.Reverse()))
        {
            await ResizeAsync(page, width, height);
            Assert.Equal(place, await PlaceAsync(page));
            await (isMarked ? IsPartAsync(page, 2) : IsWholeVideoAsync(page));
            Assert.Equal(isPlaying ? 1 : 2, await StandIn.StateAsync(page));
            await AssertNoSidewaysScrollingAsync(page);
        }

        Assert.Equal(commands, await StandIn.CommandsAsync(page));
        Assert.Single(Player.Loads);
    }

    /// <summary>The marks of the new suggestion: a longer part around this moment, or others, or none.</summary>
    [Theory]
    [EveryEngine("skim", "A1,K3", "Marked point 1 of 2")]
    [EveryEngine("skim", "K3", "Whole video")]
    [EveryEngine("watch", "", null)]
    public async Task Other_marks_while_they_play_take_nothing_away_from_what_is_seen(string engine, string verdict, string marks, string? chosen)
    {
        var id = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await PlayMarkedAsync(page, Three[0]);
        await MoveAsync(page, 105);
        var commands = await StandIn.CommandsAsync(page);

        App.Llm.ReturnsVerdict(verdict, "Another reason.", false, marks.Split(',', StringSplitOptions.RemoveEmptyEntries));
        await Api.SuggestAgainAsync(id, Ct);

        if (chosen is null)
        {
            await Expect(Choice(page)).ToHaveCountAsync(0);
        }
        else
        {
            await Expect(Chosen(page)).ToHaveAccessibleNameAsync(chosen);
        }

        await PlaysAsync(page, First, 105);
        Assert.Equal(commands, await StandIn.CommandsAsync(page));
        await ToTheEndOfAsync(page, Three[0]);
        if (marks == "A1,K3")
        {
            await BeginsAsync(page, Last);
        }
        else
        {
            await PlaysAsync(page, First, 131);
            Assert.Equal(commands, await StandIn.CommandsAsync(page));
        }

        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task A_gist_that_is_made_again_brings_its_own_marked_points(string engine, string screen)
    {
        var id = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, screen, id);
        await PlayMarkedAsync(page, Three[0]);
        await MoveAsync(page, 105);
        var commands = await StandIn.CommandsAsync(page);
        App.Llm.Returns(new GistOutput(
                "Bread again.", [new("The beginning", 0, null), new("The oven, once more", 90, null), new("The end of it", 500, null)], "Anyone.", []))
            .ReturnsVerdict("skim", "Another reason.", false, "K2");

        await Api.ReprocessAsync(id, Ct);

        await IsPartAsync(page, 1, of: 1);
        await IsCurrentAsync(page, "1:30");
        Assert.Equal(commands, await StandIn.CommandsAsync(page));
        await MoveAsync(page, 490); // which was in none of the old ones
        await IsPartAsync(page, 1, of: 1);
        await StandIn.DoAsync(page, "move(499.3)");
        await HasEndedAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Try_again_goes_on_with_the_same_part(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedThreeAsync());
        await PlayMarkedAsync(page, Three[0]);
        await Next(page).ClickAsync();
        await BeginsAsync(page, Three[1]);
        await MoveAsync(page, 210);
        await IsCurrentAsync(page, "3:20");

        await StandIn.DoAsync(page, "fail(5)");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The video could not be played.");
        await Expect(Choice(page)).ToHaveCountAsync(0);
        await Expect(Next(page)).ToHaveCountAsync(0);

        await Button(page, "Try again").ClickAsync();
        await PlaysAsync(page, First, 210);
        await IsPartAsync(page, 2);
        await ToTheEndOfAsync(page, Three[1]);
        await IsPartAsync(page, 3);
    }
}
