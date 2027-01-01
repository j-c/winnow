using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>US5: a video that cannot be played in Winnow. It says so, and one press leads to YouTube at the right moment (FR-023 to FR-026).</summary>
public sealed class US5_NotHereTests : PlayerTest
{
    private const string Refused = "YouTube does not play this video here.";
    private const string Failed = "The video could not be played.";
    private const string NotLoaded = "The player could not be loaded.";

    private static ILocator Problem(IPage page) => PlayerBox(page).GetByRole(AriaRole.Alert);

    private static ILocator TryAgain(IPage page) => Button(page, "Try again");

    private static ILocator Hint(IPage page) => PlayerBox(page).GetByRole(AriaRole.Status);

    /// <summary>One press opens YouTube at this moment, beside Winnow, and the video counts as watched.</summary>
    private async Task OpensOnYouTubeAsync(IPage page, ILocator link, int second)
    {
        var tab = await page.Context.RunAndWaitForPageAsync(() => link.ClickAsync());
        await tab.WaitForURLAsync(At(First, second));
        await tab.CloseAsync();
        var id = page.Url.Split('/').Last().Split('#')[0];
        await UntilAsync(async () => (await Api.GetItemAsync(id, Ct)).Watched, "the video was marked as watched");
    }

    [Theory]
    [EveryEngine(Screens.Phone, 150)]
    [EveryEngine(Screens.Laptop, 101)]
    [EveryEngine(Screens.Laptop, 100)]
    public async Task US5_S1_S2_S3_What_YouTube_refuses_is_one_press_away_there(string engine, string screen, int number)
    {
        Player.Refuses(First, number);
        var id = await SeedAsync();
        var gist = await (await Api.GetAsync($"/api/v1/items/{id}", Ct)).Content.ReadAsStringAsync(Ct);
        var page = await OpenGistAsync(engine, screen, id);
        var time = Time(KeyPoints(page), "3:20");

        await time.ClickAsync();

        await Expect(Problem(page)).ToHaveTextAsync(Refused);
        await Expect(Frame(page)).ToBeHiddenAsync();
        await Expect(TryAgain(page)).ToHaveCountAsync(0);
        await Expect(ClosePlayer(page)).ToBeVisibleAsync();
        await Expect(KeyPoints(page).Locator(".time").Nth(2)).ToBeFocusedAsync(); // 0:00, 1:40, 3:20
        await Expect(Current(page)).ToHaveCountAsync(0);
        Assert.Equal(gist, await (await Api.GetAsync($"/api/v1/items/{id}", Ct)).Content.ReadAsStringAsync(Ct)); // FR-026
        await OpensOnYouTubeAsync(page, WatchOnYouTube(page), 200);

        // Each time of this gist leads there now, and says so.
        await Expect(page.GetByRole(AriaRole.Link, new() { NameRegex = new("^Play from") })).ToHaveCountAsync(0);
        await OpensOnYouTubeAsync(page, KeyPoints(page).GetByRole(AriaRole.Link, new() { Name = "Open on YouTube at 6:40" }), 400);
        await OpenAboutAsync(page);
        await OpensOnYouTubeAsync(page, About(page).GetByRole(AriaRole.Link, new() { Name = "Open on YouTube at 5:00" }), 300);
        if (screen == Screens.Phone)
        {
            await Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new("^Transcript") }).ClickAsync();
        }

        await OpensOnYouTubeAsync(page, page.Locator(".transcript").GetByRole(AriaRole.Link, new() { Name = "Open on YouTube at 0:40" }), 40);
        await Expect(Problem(page)).ToHaveTextAsync(Refused);

        // Also when the message is closed: there is nothing to play any more.
        await ClosePlayer(page).ClickAsync();
        await Expect(Problem(page)).ToHaveCountAsync(0);
        await Expect(PlayVideo(page)).ToHaveCountAsync(0);
        await Expect(page.Locator(".video-screen img:visible")).ToHaveCountAsync(1);
        await Expect(WatchOnYouTube(page)).ToBeFocusedAsync();
        await OpensOnYouTubeAsync(page, KeyPoints(page).GetByRole(AriaRole.Link, new() { Name = "Open on YouTube at 3:20" }), 200);
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S1_Another_gist_is_not_concerned_and_coming_back_begins_anew(string engine, string screen)
    {
        Player.Refuses(First);
        var id = await SeedAsync(title: "Not here");
        await SeedAsync(Second, "Played here");
        var page = await OpenGistAsync(engine, screen, id);
        await PlayVideo(page).ClickAsync();
        await Expect(Problem(page)).ToHaveTextAsync(Refused);
        await Expect(WatchOnYouTube(page)).ToBeFocusedAsync(); // the player had the focus

        await ChooseAsync(page, screen, "Played here");
        await Expect(Problem(page)).ToHaveCountAsync(0);
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, Second, 200);

        await ChooseAsync(page, screen, "Not here");
        await Expect(Time(KeyPoints(page), "3:20")).ToBeVisibleAsync();
        await PlayVideo(page).ClickAsync();
        await Expect(Problem(page)).ToHaveTextAsync(Refused);
        Assert.Single(Player.Loads); // the player itself is not to blame, and stays
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S4_After_an_error_one_can_try_again(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedAsync());
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await StandIn.DoAsync(page, "move(100)");
        await IsCurrentAsync(page, "1:40");

        await StandIn.DoAsync(page, "fail(5)");

        await Expect(Problem(page)).ToHaveTextAsync(Failed);
        await Expect(Frame(page)).ToHaveCountAsync(0);
        await Expect(TryAgain(page)).ToBeFocusedAsync();
        await Expect(Current(page)).ToHaveCountAsync(0);
        Assert.Matches("&t=10[0-9]s$", await WatchOnYouTube(page).GetAttributeAsync("href")); // where it was
        await Expect(Time(KeyPoints(page), "3:20")).ToBeVisibleAsync(); // which still plays

        await TryAgain(page).ClickAsync();
        await PlaysAsync(page, First, 100);
        await Expect(Frame(page)).ToBeFocusedAsync();
        Assert.Equal(2, Player.Loads.Count);

        await StandIn.DoAsync(page, "fail(153)");
        await Expect(Problem(page)).ToHaveTextAsync(Failed);
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);
        await Expect(Problem(page)).ToHaveCountAsync(0);

        await StandIn.DoAsync(page, "fail(5)");
        await Expect(Problem(page)).ToHaveTextAsync(Failed);
        await ClosePlayer(page).ClickAsync();
        await Expect(PlayVideo(page)).ToBeFocusedAsync();
        await Expect(page.Locator(".video-screen img:visible")).ToHaveCountAsync(1);
    }

    [Theory]
    [EveryEngine(Screens.Phone, "says nothing")]
    [EveryEngine(Screens.Laptop, "is blocked")]
    public async Task US5_S4_After_ten_seconds_without_a_word_it_says_so(string engine, string screen, string what)
    {
        Expected.AddRange(["postMessage", "Failed to load resource"]);
        Player.IsSilent = what == "says nothing";
        Player.IsUnreachable = what == "is blocked";
        var page = await OpenGistAsync(engine, screen, await SeedAsync());
        var since = System.Diagnostics.Stopwatch.StartNew();
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await Expect(ClosePlayer(page)).ToBeVisibleAsync();
        await Expect(Problem(page)).ToHaveCountAsync(0);

        await Expect(Problem(page)).ToHaveTextAsync(NotLoaded, new() { Timeout = 15_000 });

        Assert.InRange(since.Elapsed.TotalSeconds, 9, 15); // it may be late while other tests keep the computer busy, but never early
        await Expect(Frame(page)).ToHaveCountAsync(0);
        await OpensOnYouTubeAsync(page, WatchOnYouTube(page), 200);

        (Player.IsSilent, Player.IsUnreachable) = (false, false);
        await TryAgain(page).ClickAsync();
        await PlaysAsync(page, First, 200);
        await Expect(Frame(page)).ToBeFocusedAsync();
        await Expect(Problem(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine("told")]
    [EveryEngine("untold")]
    public async Task Where_a_press_in_the_player_is_needed_it_says_so_until_it_plays(string engine, string block)
    {
        Player.Block = block;
        var page = await OpenAsync(engine, Screens.Window(320, "phone"), $"/items/{await SeedAsync()}");
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await Expect(Hint(page)).ToBeEmptyAsync();

        await Expect(Hint(page)).ToHaveTextAsync("Press play in the player.", new() { Timeout = block == "told" ? 2_000 : 6_000 });

        // In two lines at most, beside the buttons and not under them, and nothing gets higher for it.
        var (hint, link, row) = ((await Hint(page).BoundingBoxAsync())!, (await WatchOnYouTube(page).BoundingBoxAsync())!, (await PlayerBox(page).Locator(".video-row").BoundingBoxAsync())!);
        Assert.True(hint.X + hint.Width <= link.X, "The hint goes on under the button.");
        Assert.True(await Hint(page).EvaluateAsync<double>("e => e.scrollHeight / parseFloat(getComputedStyle(e).lineHeight)") < 2.5, "It has more than two lines.");
        Assert.True(hint.Y >= row.Y && hint.Y + hint.Height <= row.Y + row.Height, "It does not fit into its row.");
        Assert.Equal(52, row.Height);
        await AssertNoSidewaysScrollingAsync(page);

        await page.FrameLocator("iframe").GetByRole(AriaRole.Button, new() { Name = "Play" }).ClickAsync();
        await Expect(Hint(page)).ToBeEmptyAsync();
        await PlaysAsync(page, First, 200);
        await StandIn.DoAsync(page, "pause()");
        await AWhileAsync(page, 4_500); // a player that is paused says nothing, and that is no reason for anything
        await Expect(Hint(page)).ToBeEmptyAsync();
        await Expect(Problem(page)).ToHaveCountAsync(0);
    }

    /// <summary>All of what the row can have, in the narrowest window.</summary>
    [Theory]
    [EveryEngine]
    public async Task The_buttons_after_a_failure_fit_into_the_narrowest_window(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(320, "phone"), $"/items/{await SeedAsync()}");
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await StandIn.DoAsync(page, "fail(5)");
        await Expect(Problem(page)).ToHaveTextAsync(Failed);

        await AssertNoSidewaysScrollingAsync(page);
        var before = 0d;
        foreach (var button in new[] { TryAgain(page), WatchOnYouTube(page), ClosePlayer(page) })
        {
            var box = (await button.BoundingBoxAsync())!;
            Assert.True(box.X >= before && box.X + box.Width <= 320 && box is { Width: >= 44, Height: >= 44 }, $"A button of {box.Width} × {box.Height} stands at {box.X}, and the one before ends at {before}.");
            before = box.X + box.Width;
        }
    }
}
