using System.Text.Json;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US3: a strip under the video shows where the key points and the marked parts are, and plays from where it is pressed.</summary>
public sealed class US3_StripTests : MarkedTest
{
    private sealed record Sign(double Start, double End, double Width, double Height, bool IsPart, bool IsNow);

    /// <summary>Each sign on the strip, with its beginning and end as a share of the whole length.</summary>
    private static async Task<Sign[]> SignsAsync(IPage page) => JsonSerializer.Deserialize<Sign[]>(
        await Strip(page).EvaluateAsync<string>(
            """
            strip => {
              const line = strip.querySelector('.timeline-line').getBoundingClientRect()
              return JSON.stringify([...strip.querySelectorAll('i')].map((sign) => {
                const { left, right, width, height } = sign.getBoundingClientRect()
                const isPart = sign.matches('.timeline-part')
                const middle = (left + right) / 2
                return {
                  Start: ((isPart ? left : middle) - line.left) / line.width, End: ((isPart ? right : middle) - line.left) / line.width,
                  Width: width, Height: height, IsPart: isPart, IsNow: sign.matches('.now'),
                }
              }))
            }
            """))!;

    private static async Task StandsAsync(IPage page, (int Start, int? End)[] expected)
    {
        var signs = (await SignsAsync(page)).OrderBy(sign => sign.Start).ToArray();
        Assert.Equal(expected.Length, signs.Length);
        foreach (var ((start, end), sign) in expected.Zip(signs))
        {
            Assert.Equal(end is not null, sign.IsPart);
            Assert.Equal(start / 600d, sign.Start, 0.01);
            Assert.Equal((end ?? start) / 600d, sign.End, 0.01);
        }
    }

    /// <summary>Exactly the entry that is the current one in the list, or none.</summary>
    private static async Task IsNowAsync(IPage page, int? start)
    {
        await UntilAsync(
            async () => (await SignsAsync(page)).Where(sign => sign.IsNow).Select(sign => (int?)Math.Round(sign.Start * 600)).DefaultIfEmpty(null).SingleOrDefault(-1) is var now
                && (now == start || (now is not null && start is not null && Math.Abs(now.Value - start.Value) <= 6)),
            $"the strip showed {start} as the current one");
    }

    [Theory]
    [EveryEngine(360)]
    [EveryEngine(800)]
    [EveryEngine(1440)]
    [EveryEngine(3440)]
    public async Task US3_S1_S2_Every_entry_stands_at_its_place_and_the_current_one_is_that_of_the_list(string engine, int width)
    {
        var page = await OpenAsync(engine, new Screen($"window of {width}", width, 900, string.Empty, ScreenWidth: width == 360 ? 360 : Math.Max(width, 1920), ScreenHeight: 1440), $"/items/{await SeedThreeAsync()}");
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        (int, int?)[] expected = [(0, null), (100, 130), (200, 230), (230, 400), (400, null)];

        await StandsAsync(page, expected);
        await IsNowAsync(page, null);

        await PlayMarkedAsync(page, Three[0]);
        await StandsAsync(page, expected);
        await IsNowAsync(page, 100);
        await ToTheEndOfAsync(page, Three[0]);
        await BeginsAsync(page, Three[1]);
        await IsNowAsync(page, 200);
        await StandIn.DoAsync(page, "move(5)");
        await IsCurrentAsync(page, "0:00");
        await IsNowAsync(page, 0);
        await StandIn.DoAsync(page, "move(450)");
        await IsCurrentAsync(page, "6:40");
        await IsNowAsync(page, 400);

        await ClosePlayer(page).ClickAsync();
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await IsNowAsync(page, null);
        await StandsAsync(page, expected);
    }

    /// <summary>As with <see cref="US1_PartsTests"/>, but on the strip: the entry after a part is not shown there for a moment either.</summary>
    [Theory]
    [EveryEngine]
    public async Task US3_S2_The_entry_after_a_part_is_never_the_current_one_on_the_strip(string engine)
    {
        StartApp();
        var id = await App.SeedGistAsync(
            First, "Rye at home", additions: [new(300, "The dough on the table", AdditionKind.Substance)], verdict: "skim", marks: ["K1", "A1"], cancellationToken: Ct);
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await PlayMarkedAsync(page, new("0:00", 0, 200));
        await page.EvaluateAsync(
            """
            () => {
              window.shown = []
              const look = () => {
                const place = Math.round(parseFloat(document.querySelector('.video-column .timeline .now')?.style.left) * 6)
                if (!Number.isNaN(place) && place !== shown.at(-1)) shown.push(place)
              }
              look()
              new MutationObserver(look).observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ['class'] })
            }
            """);

        await StandIn.DoAsync(page, "move(199.3)");
        await BeginsAsync(page, new("5:00", 300, 400));

        var shown = await page.EvaluateAsync<int[]>("shown");
        Assert.Equal([0, 300], shown);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US3_S3_A_press_plays_the_marked_part_or_from_the_nearest_entry(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedThreeAsync());

        await PressAsync(page, 390); // near the end of the third part, where the next entry is nearer
        await PlaysAsync(page, First, 230);
        await IsCurrentAsync(page, "3:50");
        await IsWholeVideoAsync(page); // it was closed

        await PressAsync(page, 560);
        await PlaysAsync(page, First, 400);
        await MarkedPoints(page).ClickAsync();
        await BeginsAsync(page, Three[0]);

        await PressAsync(page, 215);
        await BeginsAsync(page, Three[1]);
        await IsPartAsync(page, 2);

        await PressAsync(page, 20);
        await PlaysAsync(page, First, 0);
        await IsWholeVideoAsync(page);
        Assert.Single(Player.Loads);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S3_What_YouTube_refuses_is_opened_there(string engine, string screen)
    {
        Player.Refuses(First);
        var id = await SeedThreeAsync();
        var page = await OpenGistAsync(engine, screen, id);
        await PlayVideo(page).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("YouTube does not play this video here.");

        var tab = await page.Context.RunAndWaitForPageAsync(() => PressAsync(page, 215));

        await tab.WaitForURLAsync(At(First, 200));
        await tab.CloseAsync();
        await IsWatchedAsync(id);
        await Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S4_Without_marked_points_it_shows_the_key_points(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedUnmarkedAsync(First));

        await StandsAsync(page, [(0, null), (200, null), (400, null)]);
        await PressAsync(page, 290);
        await PlaysAsync(page, First, 200);
        await IsNowAsync(page, 200);
    }

    /// <summary>FR-014: by their size and shape, for whoever does not see the colours. FR-016: large enough, and only for a pointer.</summary>
    [Theory]
    [EveryEngine(ForcedColors.None)]
    [EveryEngine(ForcedColors.Active)]
    public async Task Each_kind_can_be_told_apart_without_colours_and_only_a_pointer_needs_it(string engine, ForcedColors colours)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedThreeAsync());
        await page.EmulateMediaAsync(new() { ForcedColors = colours });
        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await IsNowAsync(page, 0);
        await StandIn.DoAsync(page, "pause()");

        var signs = await SignsAsync(page);
        var (now, entry, part) = (signs.Single(s => s.IsNow), signs.Single(s => s is { IsNow: false, IsPart: false }), signs.First(s => s.IsPart));
        Assert.True(now.Height > part.Height && part.Height > entry.Height, $"{now.Height}, {part.Height} and {entry.Height} px high.");
        Assert.True(now.Width > entry.Width && part.Width > entry.Width, $"{now.Width}, {part.Width} and {entry.Width} px wide.");
        Assert.NotEqual("none", await Strip(page).Locator(".now").EvaluateAsync<string>("e => getComputedStyle(e).outlineStyle"));
        await IsSeenAsync(page);

        Assert.True((await Strip(page).BoundingBoxAsync())!.Height >= 23.9);
        await Expect(Strip(page)).ToHaveAttributeAsync("aria-hidden", "true");
        await Expect(Strip(page).Locator("a, button, input, [tabindex]")).ToHaveCountAsync(0);
    }

    /// <summary>No sign has the colour of what is behind it.</summary>
    private static async Task IsSeenAsync(IPage page) => Assert.Equal(0, await Strip(page).EvaluateAsync<int>(
        "strip => [...strip.querySelectorAll('i')].filter(sign => [getComputedStyle(document.body).backgroundColor, 'rgba(0, 0, 0, 0)'].includes(getComputedStyle(sign).backgroundColor)).length"));

    [Theory]
    [EveryEngine]
    public async Task Fifteen_entries_can_each_be_seen_on_a_phone(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedLongAsync());

        var signs = (await SignsAsync(page)).OrderBy(sign => sign.Start).ToList();

        Assert.Equal(15, signs.Count);
        Assert.All(signs, sign => Assert.True(sign.Width >= 3, $"One is {sign.Width} px wide."));
        Assert.All(signs.Zip(signs.Skip(1)), pair => Assert.True(pair.Second.Start - pair.First.Start > 0.005, $"Two stand at {pair.First.Start} and {pair.Second.Start}."));
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone, false)]
    [EveryEngine(Screens.Laptop, true)]
    public async Task Without_a_known_length_there_is_none_and_a_column_keeps_its_room(string engine, string screen, bool hasRoom)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLastAsync(durationSeconds: null));
        await Expect(page.Locator(".timeline-line")).ToHaveCountAsync(0);
        await Expect(Strip(page)).ToHaveCountAsync(hasRoom ? 1 : 0);

        await PlayMarkedAsync(page, Last);
        await Expect(page.Locator(".timeline-line")).ToHaveCountAsync(0);
        await Expect(Strip(page)).ToHaveCountAsync(hasRoom ? 1 : 0);
    }

    /// <summary>In a column its room is there before the gist is, so the buttons do not jump.</summary>
    [Theory]
    [EveryEngine]
    public async Task In_a_column_the_room_is_there_from_the_beginning(string engine)
    {
        var id = await SeedUnmarkedAsync(First);
        var page = await OpenAsync(engine, Screens.Laptop);
        var mayAnswer = new TaskCompletionSource();
        await page.RouteAsync($"**/api/v1/items/{id}", async route =>
        {
            await mayAnswer.Task;
            await route.ContinueAsync();
        });
        await RowOf(page, "Whole and good").GetByRole(AriaRole.Link).ClickAsync();
        await Expect(PlayVideo(page)).ToBeVisibleAsync(); // from what the list knows
        await Expect(page.Locator(".timeline-line")).ToHaveCountAsync(0);
        var before = await PlacesAsync(page, ".video-screen", ".timeline", ".video-row", ".play-video");

        mayAnswer.SetResult();
        await Expect(page.Locator(".timeline-line")).ToHaveCountAsync(1);

        Assert.Equal(before, await PlacesAsync(page, ".video-screen", ".timeline", ".video-row", ".play-video"));
    }
}
