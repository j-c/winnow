using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>US1: one player for all gists, which is loaded once and never plays what is not open (research R3).</summary>
public sealed class US1_OnePlayerTests : PlayerTest
{
    private async Task<string[]> SeedThreeAsync() =>
        [await SeedAsync(First, "The first"), await SeedAsync(Second, "The second"), await SeedAsync(Third, "The third")];

    /// <summary>SC-001. On a phone the list lies between the gists.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S5_Three_gists_are_played_one_after_the_other_without_a_tab_and_loaded_once(string engine, string screen)
    {
        var ids = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, screen, ids[0]);
        var tabs = CountTabs(page);
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);

        foreach (var (title, video) in new[] { ("The second", Second), ("The third", Third) })
        {
            await ChooseAsync(page, screen, title);
            await Expect(PlayVideo(page)).ToBeVisibleAsync();
            await Expect(Frame(page)).ToBeHiddenAsync();
            await AWhileAsync(page, 400);
            Assert.NotEqual(1, await StandIn.StateAsync(page)); // the last one ended, and this one does not start by itself

            await Time(KeyPoints(page), "3:20").ClickAsync();
            await PlaysAsync(page, video, 200);
            await Expect(Frame(page)).ToBeVisibleAsync();
        }

        Assert.Single(Player.Loads);
        Assert.Equal(0, tabs());
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task Back_leads_through_the_gists_only(string engine)
    {
        var ids = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, ids[0]);
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await ChooseAsync(page, Screens.Laptop, "The second");
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, Second, 200);
        await Time(KeyPoints(page), "6:40").ClickAsync();
        await PlaysAsync(page, Second, 400);

        await page.GoBackAsync();

        await Expect(Title(page)).ToHaveTextAsync("The first");
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await Expect(Frame(page)).ToBeHiddenAsync();
    }

    [Theory]
    [EveryEngine]
    public async Task Another_gist_chosen_before_the_player_answers_leaves_nothing_that_plays(string engine)
    {
        Player.IsSilent = true;
        var ids = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, ids[0]);
        await PlayVideo(page).ClickAsync();
        await UntilAsync(() => Task.FromResult(Player.Loads.Count == 1), "the player was loaded");

        Player.IsSilent = false;
        await ChooseAsync(page, Screens.Laptop, "The second");
        await Expect(Frame(page)).ToHaveCountAsync(0); // it could not be told to stop
        await AWhileAsync(page);
        await Expect(PlayVideo(page)).ToBeVisibleAsync();

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, Second, 200);
    }

    [Theory]
    [EveryEngine]
    public async Task What_the_player_still_says_about_the_last_video_changes_nothing(string engine)
    {
        var ids = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, ids[0]);
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await ChooseAsync(page, Screens.Laptop, "The second");

        await StandIn.DoAsync(page, "play()"); // as a key for media on the keyboard would

        await UntilAsync(async () => await StandIn.StateAsync(page) == 5, "it was stopped again");
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await Expect(Frame(page)).ToBeHiddenAsync();
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", At(Second, 0));
    }

    [Theory]
    [EveryEngine(Screens.Phone, "settings")]
    [EveryEngine(Screens.Laptop, "settings")]
    [EveryEngine(Screens.Laptop, "rating")]
    [EveryEngine(Screens.Laptop, "check")]
    public async Task Another_page_ends_playback_and_takes_the_player_away(string engine, string screen, string to)
    {
        var ids = await SeedThreeAsync();
        await Api.RateAsync(ids[0], "skip", Ct);
        var rating = (await Api.GetRatingsAsync(Ct)).Ratings.Single().Id;
        var page = await OpenAsync(engine, screen, to switch { "rating" => $"/taste/ratings/{rating}", "check" => "/taste/check", _ => "/settings" });
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link).First.ClickAsync();
        await RowOf(page, "The first").GetByRole(AriaRole.Link).ClickAsync();
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);

        await page.EvaluateAsync("history.go(-2)");
        await Expect(page.Locator(".columns")).ToHaveCountAsync(0);
        await Expect(page.Locator("iframe")).ToHaveCountAsync(0);

        await page.EvaluateAsync("history.go(2)");
        await Expect(Title(page)).ToHaveTextAsync("The first");
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await AWhileAsync(page, 300);
        await Expect(page.Locator("iframe")).ToHaveCountAsync(0);
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);
        Assert.Equal(2, Player.Loads.Count);
    }

    [Theory]
    [EveryEngine]
    public async Task The_sign_in_after_an_ended_session_takes_the_player_away_and_leads_back_to_the_gist(string engine)
    {
        Expected.AddRange(["401", "EventSource", "access control checks"]);
        App.WithFormsSignIn();
        var id = await SeedAsync(First, "The first");
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
        var page = await context.NewPageAsync();
        await page.GotoAsync($"/items/{id}");
        await SignInAsync(page);
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);

        await context.ClearCookiesAsync();
        await OpenSuggestionAsync(page);
        await Button(Gist(page), "Watch").ClickAsync();

        await Expect(page.GetByLabel("Password")).ToBeVisibleAsync();
        await Expect(page.Locator("iframe")).ToHaveCountAsync(0);
        await SignInAsync(page);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await Expect(page.Locator("iframe")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Deleted_here_it_ends(string engine, string screen)
    {
        var ids = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, screen, ids[0]);
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);

        await Button(Gist(page), "Delete").ClickAsync();
        await PlaysAsync(page, First, 0); // not before the owner has said so
        await Button(page.GetByRole(AriaRole.Dialog), "Delete").ClickAsync();

        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(Frame(page)).ToBeHiddenAsync();
        await UntilAsync(async () => await StandIn.StateAsync(page) == 5, "the player stopped");
    }

    [Theory]
    [EveryEngine]
    public async Task Deleted_elsewhere_it_goes_on_like_the_gist_until_the_owner_wants_something_of_it(string engine)
    {
        Expected.Add("404");
        var ids = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, Screens.Laptop, ids[0]);
        await Api.RateAsync(ids[0], "skip", Ct);
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);

        (await Api.CallAsync(HttpMethod.Delete, $"/items/{ids[0]}", cancellationToken: Ct)).EnsureSuccessStatusCode();
        await Expect(RowOf(page, "The first")).ToHaveCountAsync(0);
        await AWhileAsync(page);
        await Expect(Frame(page)).ToBeVisibleAsync();
        await Expect(Title(page)).ToHaveTextAsync("The first");
        await PlaysAsync(page, First, 200);

        await OpenSuggestionAsync(page);
        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Title(page)).ToHaveTextAsync("This gist was deleted");
        await Expect(page.Locator(".video-column").GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
        await Expect(Frame(page)).ToBeHiddenAsync();
        await UntilAsync(async () => await StandIn.StateAsync(page) == 5, "the player stopped");
    }
}
