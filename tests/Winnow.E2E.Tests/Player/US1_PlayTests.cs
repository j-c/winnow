using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>US1: a press on a time or on "Play video" plays the video in Winnow, and nothing around it moves.</summary>
public sealed class US1_PlayTests : PlayerTest
{
    private readonly ManualResetEventSlim _gate = new();

    /// <summary>Everything that the page asks another server for.</summary>
    private static List<string> Listen(IPage page)
    {
        List<string> servers = [];
        page.Request += (_, request) =>
        {
            lock (servers)
            {
                servers.Add(new Uri(request.Url).Host);
            }
        };
        return servers;
    }

    [Theory]
    [EveryEngine(Screens.Phone, "")]
    [EveryEngine(Screens.Tablet, "")]
    [EveryEngine(Screens.Laptop, "")]
    [EveryEngine(Screens.Laptop, "#t200")]
    [EveryEngine(Screens.Wide, "")]
    public async Task US1_S1_Until_a_press_there_is_a_picture_and_nothing_of_the_player(string engine, string screen, string moment)
    {
        var id = await SeedAsync();
        var page = await OpenAsync(engine, screen);
        var servers = Listen(page);
        await page.GotoAsync($"/items/{id}{moment}");

        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await Expect(WatchOnYouTube(page)).ToHaveCountAsync(1);
        await Expect(WatchOnYouTube(page)).ToHaveAttributeAsync("href", At(First, 0));
        await UntilAsync(() => page.Locator(".video-screen img:visible").EvaluateAsync<bool>("i => i.complete && i.naturalWidth === 480"), "the picture was there");
        await Expect(ClosePlayer(page)).ToBeHiddenAsync();
        await AWhileAsync(page);

        await Expect(page.Locator("iframe, video, audio")).ToHaveCountAsync(0);
        Assert.Empty(Player.Loads);
        Assert.All(servers.Distinct(), host => Assert.True(host == new Uri(Address).Host || host.EndsWith(".ytimg.com", StringComparison.Ordinal), host));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S2_From_the_picture_it_plays_from_the_beginning(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedAsync());
        string[] parts = Screens.Named(screen).Layout == "phone" ? [".bar"] : [".bar", ".list-column", ".gist-column", ".video-column", ".transcript-column", ".gist h1", ".transcript li", ".moment"];
        if (Screens.Named(screen).Layout != "phone")
        {
            await Expect(page.Locator(".transcript li")).ToHaveCountAsync(60); // it is loaded by itself, and may come later than the gist
        }

        var before = await PlacesAsync(page, parts);
        var picture = (await page.Locator(".video-screen:visible").BoundingBoxAsync())!;

        await PlayVideo(page).ClickAsync();

        await PlaysAsync(page, First, 0);
        await Expect(Frame(page)).ToBeVisibleAsync();
        await Expect(PlayVideo(page)).ToHaveCountAsync(0);
        await Expect(page.Locator(".video-screen:visible")).ToHaveCountAsync(1);
        Assert.Equal(before, await PlacesAsync(page, parts));
        await AssertNoSidewaysScrollingAsync(page);
        if (Screens.Named(screen).Layout != "phone")
        {
            var player = (await Frame(page).BoundingBoxAsync())!;
            Assert.Equal((picture.X, picture.Y, picture.Width, picture.Height), (player.X, player.Y, player.Width, player.Height));
        }

        // What Winnow tells YouTube (contracts/player.md), and nothing of who asks but the address of the server.
        var address = Assert.Single(Player.Loads);
        Assert.Equal($"/embed/{First}", address.AbsolutePath);
        Assert.Equal(("1", "1", "1", "0", Address), (Player.Setting("enablejsapi"), Player.Setting("autoplay"), Player.Setting("playsinline"), Player.Setting("start"), Player.Setting("origin")));
    }

    [Theory]
    [EveryEngine("a click on the picture")]
    [EveryEngine("Enter")]
    [EveryEngine("Space")]
    public async Task US1_S2_The_picture_plays_it_as_well_and_so_does_the_keyboard(string engine, string with)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());

        await (with switch
        {
            "Enter" => PlayVideo(page).PressAsync("Enter"),
            "Space" => PlayVideo(page).PressAsync("Space"),
            _ => ClickPictureAsync(),
        });

        await PlaysAsync(page, First, 0);
        await Expect(Frame(page)).ToBeFocusedAsync(); // the button that was pressed is gone

        async Task ClickPictureAsync()
        {
            var box = (await page.Locator(".video-screen:visible").BoundingBoxAsync())!;
            await page.Mouse.ClickAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2));
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S3_A_time_plays_from_there_and_opens_no_tab(string engine, string screen)
    {
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, screen, id);
        var tabs = CountTabs(page);

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);
        Assert.Equal("200", Player.Setting("start"));
        await Expect(Time(KeyPoints(page), "3:20")).ToBeFocusedAsync();

        await Time(KeyPoints(page), "1:40").ClickAsync(); // a marked part of what watching adds
        await PlaysAsync(page, First, 100);

        await OpenAboutAsync(page);
        await Time(About(page), "5:00").ClickAsync();
        await PlaysAsync(page, First, 300);

        if (Screens.Named(screen).Layout == "phone")
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Transcript") }).ClickAsync();
        }

        await Time(page.Locator(".transcript"), "0:40").ClickAsync();
        await PlaysAsync(page, First, 40);

        Assert.Single(Player.Loads);
        Assert.Equal(0, tabs());
        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
        await AssertNotReloadedAsync(page);
    }

    /// <summary>FR-011: what the owner was reading stands at the same pixel. Only the transcript goes to what is being said (007 FR-021).</summary>
    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S3_The_gist_and_the_list_stay_where_they_were_scrolled_to(string engine, string screen)
    {
        await SeedAsync(Second, "Another one");
        await App.SeedDoneItemsAsync(30, cancellationToken: Ct);
        var page = await OpenGistAsync(engine, screen, await SeedAsync());
        await page.SetViewportSizeAsync(Screens.Named(screen).Width, 640); // so that each of them can scroll
        await OpenAboutAsync(page);
        await page.Locator(".transcript-column").EvaluateAsync("e => { e.scrollTop = 500 }");
        await page.Locator(".list-column").EvaluateAsync("e => { e.scrollTop = 90 }");
        var time = Time(KeyPoints(page), "6:40");
        await ReadAsync(time, 20);
        var before = await WhereAsync();

        await time.ClickAsync();
        await PlaysAsync(page, First, 400);
        Assert.Equal(before, await WhereAsync());
        var line = page.Locator(".transcript li[aria-current=true]");
        await Expect(line).ToContainTextAsync("6:40");
        await Expect(line).ToBeInViewportAsync();
        await RestsAsync(line);
        var transcript = await ScrolledAsync(page.Locator(".transcript-column"));

        await ClosePlayer(page).ClickAsync();
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await AWhileAsync(page, 200);
        Assert.Equal(before, await WhereAsync());
        Assert.Equal(transcript, await ScrolledAsync(page.Locator(".transcript-column")));

        async Task<int[]> WhereAsync() => [await ScrolledAsync(Gist(page)), await ScrolledAsync(page.Locator(".list-column"))];
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S4_Another_time_moves_the_same_player_there_whatever_it_did_before(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await PlaysAsync(page, First, 200);

        await Time(KeyPoints(page), "6:40").ClickAsync(); // while it plays
        await PlaysAsync(page, First, 400);

        await StandIn.DoAsync(page, "pause()");
        await Time(KeyPoints(page), "1:40").ClickAsync(); // while it is paused
        await PlaysAsync(page, First, 100);

        await StandIn.DoAsync(page, "move(550)"); // after the player's own controls
        await PlaysAsync(page, First, 550);
        await Time(KeyPoints(page), "1:40").ClickAsync();
        await PlaysAsync(page, First, 100);

        await Time(KeyPoints(page), "3:20").ClickAsync(); // two quick presses, of which the last one counts
        await Time(KeyPoints(page), "6:40").ClickAsync();
        await PlaysAsync(page, First, 400);
        await AWhileAsync(page);
        await PlaysAsync(page, First, 400);
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S4_Two_presses_before_the_player_is_there_end_at_the_last_one(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());

        // In one breath, as no hand can: the second comes before the frame has loaded anything.
        await KeyPoints(page).EvaluateAsync("list => { const [, , second, third] = list.querySelectorAll('.time'); second.click(); setTimeout(() => third.click()) }");

        await PlaysAsync(page, First, 400);
        await AWhileAsync(page);
        await PlaysAsync(page, First, 400);
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S8_A_video_without_a_gist_can_be_played_as_well(string engine, string screen)
    {
        Expected.Add("ailed");
        App.Captions.For(Second, () =>
        {
            _gate.Wait(TimeSpan.FromSeconds(30));
            return CaptionResult.Failed(FailureCode.NoCaptions, "No captions are available for this video.");
        });
        StartApp();
        var page = await OpenGistAsync(engine, screen, await Api.SubmitLinkAsync("https://youtu.be/" + Second, Ct).ItemIdAsync());
        await Expect(Gist(page)).ToContainTextAsync("Reading the captions…");
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, Second, 0);

        _gate.Set();
        await Expect(Gist(page)).ToContainTextAsync("No captions are available for this video.");
        await PlaysAsync(page, Second, 0); // what becomes of the item does not stop it
        await ClosePlayer(page).ClickAsync();
        await PlayVideo(page).ClickAsync();

        await PlaysAsync(page, Second, 0);
        Assert.Single(Player.Loads);
    }

    public override async ValueTask DisposeAsync()
    {
        _gate.Set();
        await base.DisposeAsync();
        _gate.Dispose();
    }
}
