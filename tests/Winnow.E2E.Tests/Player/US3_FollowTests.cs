using System.Text.Json.Nodes;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>US3: the page goes on with the key points as long as the owner has the current one in sight (FR-019 to FR-022).</summary>
public sealed class US3_FollowTests : PlayerTest
{
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S2_The_page_goes_on_with_the_key_points_and_only_as_far_as_needed(string engine, string screen)
    {
        var page = await PlayFromTheThirdAsync(engine, screen);
        var moved = 0;

        foreach (var entry in FromTheThird[1..])
        {
            var (_, end) = await SeenAsync(page);
            var (_, bottom) = await RestsAsync(Time(KeyPoints(page), entry.Time).Locator("xpath=ancestor::li"));
            var before = await ScrolledToAsync(page);

            await RunsIntoAsync(page, entry);

            await IsWholeAsync(page);
            await Expect(BackToNow(page)).ToHaveCountAsync(0);
            Assert.Equal(before + Math.Max(0, bottom - end), await ScrolledToAsync(page), 1.5d);
            moved += bottom > end + 1 ? 1 : 0;
        }

        Assert.True(moved >= 3, $"The page had to move only {moved} times, so this shows little.");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S3_S4_Whoever_has_scrolled_away_is_left_alone_and_can_go_back(string engine, string screen)
    {
        var page = await PlayFromTheThirdAsync(engine, screen);
        await RunsIntoAsync(page, FromTheThird[1]);
        await RunsIntoAsync(page, FromTheThird[2]); // from the top this one is out of sight on every screen

        foreach (var (place, first, second) in new[] { ("the top", FromTheThird[3], FromTheThird[4]), ("the end", FromTheThird[5], FromTheThird[6]) })
        {
            await ScrollToAsync(page, place == "the top" ? 0 : 100_000);
            await Expect(BackToNow(page)).ToBeVisibleAsync();
            var before = await ScrolledToAsync(page);
            foreach (var entry in new[] { first, second })
            {
                await RunsIntoAsync(page, entry);
                await Expect(BackToNow(page)).ToHaveTextAsync($"Back to now · {entry.Time}");
                await AWhileAsync(page, 200);
                Assert.Equal(before, await ScrolledToAsync(page));
            }

            await BackToNow(page).ClickAsync();
            await Expect(BackToNow(page)).ToHaveCountAsync(0);
            await IsWholeAsync(page);
            await Expect(Current(page).Locator(".time")).ToBeFocusedAsync();
        }

        await RunsIntoAsync(page, FromTheThird[7]); // and the page follows again
        await IsWholeAsync(page);
        await RunsIntoAsync(page, FromTheThird[8]);
        await IsWholeAsync(page);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S4_Scrolling_back_by_hand_is_enough(string engine, string screen)
    {
        var page = await PlayFromTheThirdAsync(engine, screen);
        await RunsIntoAsync(page, FromTheThird[1]);
        await RunsIntoAsync(page, FromTheThird[2]);
        var there = await ScrolledToAsync(page);
        await ScrollToAsync(page, 0);
        await RunsIntoAsync(page, FromTheThird[3]);
        await Expect(BackToNow(page)).ToBeVisibleAsync();

        await ScrollToAsync(page, there);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);

        foreach (var entry in FromTheThird[4..8])
        {
            await RunsIntoAsync(page, entry);
            await IsWholeAsync(page);
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone, 560)]
    [EveryEngine(Screens.Laptop, 600)]
    public async Task US3_S5_From_the_top_the_first_key_point_further_down_does_not_move_the_page(string engine, string screen, int height)
    {
        var isLow = screen == Screens.Phone;
        var page = await OpenLongAsync(engine, screen, height, isLow ? "How it works" : "How the machine works, and why it took so many years until somebody had built one that did not stop every night");
        if (!isLow)
        {
            await OpenSuggestionAsync(page); // more to read before the key points
        }

        await PlayVideo(page).ClickAsync();

        await IsCurrentAsync(page, "0:00");
        await Expect(BackToNow(page)).ToHaveTextAsync("Back to now · 0:00");
        Assert.Equal(0, await ScrolledToAsync(page));
        await RunsIntoAsync(page, ("0:45", 45));
        await Expect(BackToNow(page)).ToHaveTextAsync("Back to now · 0:45");
        Assert.Equal(0, await ScrolledToAsync(page));
    }

    /// <summary>In the first attempt this scroll was taken for one of the browser's, because the player had just come.</summary>
    [Theory]
    [EveryEngine]
    public async Task One_long_scroll_right_after_the_player_was_docked_stops_it(string engine)
    {
        var page = await OpenLongAsync(engine, Screens.Phone);
        await ReadAsync(Entries(page).Nth(2), 200);
        await Entries(page).Nth(2).Locator(".time").ClickAsync();
        await Expect(ClosePlayer(page)).ToBeVisibleAsync();
        await RestsAsync(Entries(page).Nth(2));

        await page.EvaluateAsync("scrollBy(0, 1200)");

        await IsCurrentAsync(page, "1:25");
        await Expect(BackToNow(page)).ToBeVisibleAsync();
        var before = await ScrolledToAsync(page);
        await RunsIntoAsync(page, FromTheThird[1]);
        Assert.Equal(before, await ScrolledToAsync(page));
    }

    /// <summary>
    /// FR-022, and nothing slides: between two frames the page is either where it was or where it goes. The transcript follows by itself, but not
    /// when the owner has scrolled away in it (007 FR-022).
    /// </summary>
    [Theory]
    [EveryEngine]
    public async Task Only_the_gist_moves_at_once_and_the_focus_stays(string engine)
    {
        StartApp();
        await App.SeedDoneItemsAsync(30, cancellationToken: Ct);
        var page = await PlayFromTheThirdAsync(engine, Screens.Laptop);
        var transcript = page.Locator(".transcript-column");
        await transcript.EvaluateAsync("e => { e.scrollTop = e.scrollHeight }"); // none of what is said meanwhile stands there
        await Expect(transcript.GetByRole(AriaRole.Button, new() { NameRegex = new("^Back to now") })).ToBeVisibleAsync();
        await RestsAsync(transcript.Locator("li").Last);
        await page.Locator(".list-column").EvaluateAsync("e => { e.scrollTop = 90 }");
        await Rows(page).Nth(4).GetByRole(AriaRole.Link).FocusAsync(); // which is in sight
        await RestsAsync(Rows(page).Nth(4));
        var before = await OthersAsync();
        var moved = false;

        foreach (var entry in FromTheThird[1..6])
        {
            await page.EvaluateAsync(
                $$"""
                () => {
                  window.seen = []
                  const look = () => { const to = Math.round({{Scroller}}.scrollTop); if (seen.at(-1) !== to) seen.push(to); window.looking = requestAnimationFrame(look) }
                  look()
                }
                """);
            await RunsIntoAsync(page, entry);
            var seen = await page.EvaluateAsync<int[]>("() => { cancelAnimationFrame(looking); return seen }");
            Assert.True(seen.Length <= 2, $"It was at {string.Join(", ", seen)}.");
            moved |= seen.Length == 2;
            Assert.Equal(before, await OthersAsync());
        }

        Assert.True(moved, "The page did not have to move, so this shows nothing.");

        Task<string> OthersAsync() => page.EvaluateAsync<string>(
            "() => [document.querySelector('.list-column').scrollTop, document.querySelector('.transcript-column').scrollTop, document.scrollingElement.scrollTop, document.activeElement.textContent].join(' ')");
    }

    /// <summary>FR-021.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task The_way_back_is_in_sight_anywhere_in_the_gist_and_covers_neither_the_player_nor_the_last_buttons(string engine, string screen)
    {
        var page = await OpenLongAsync(engine, screen);
        await Entries(page).Nth(5).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "3:20");
        await StandIn.DoAsync(page, "pause()");
        var length = await page.EvaluateAsync<double>($"{Scroller}.scrollHeight");
        var shown = 0;

        for (var part = 0; part <= 20; part++)
        {
            await page.EvaluateAsync($$"""
                part => { const e = {{Scroller}}; e.scrollTop = (e.scrollHeight - e.clientHeight) * part; return new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))) }
                """, part / 20d);
            var (seen, (top, bottom)) = (await SeenAsync(page), await RestsAsync(Current(page)));
            var isInSight = bottom > seen.Top + 2 && top < seen.Bottom - 2;
            var isOut = bottom < seen.Top || top > seen.Bottom;
            if (!isInSight && !isOut)
            {
                continue; // just at the edge
            }

            await Expect(BackToNow(page)).ToHaveCountAsync(isOut ? 1 : 0);
            Assert.Equal(length, await page.EvaluateAsync<double>($"{Scroller}.scrollHeight")); // it takes no room
            if (isOut)
            {
                shown++;
                var (button, player) = ((await BackToNow(page).BoundingBoxAsync())!, (await PlayerBox(page).BoundingBoxAsync())!);
                Assert.True(button.Height >= 44 && button.Width >= 44, $"It is only {button.Width} × {button.Height}.");
                Assert.True(button.Y >= seen.Top && button.Y + button.Height <= seen.Bottom, "It is not whole in sight.");
                var isOver = button.X < player.X + player.Width && player.X < button.X + button.Width && button.Y < player.Y + player.Height && player.Y < button.Y + button.Height;
                Assert.False(isOver, "It is over the player.");
            }
        }

        Assert.True(shown >= 5, $"It was needed at only {shown} places.");
        await Button(About(page), "About this gist").ClickAsync(); // at the end nothing is under it
        await Expect(About(page).Locator(".fold-content")).ToBeVisibleAsync();
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task A_new_gist_has_its_own_current_one_and_the_page_goes_on_with_that(string engine, string screen)
    {
        var page = await PlayFromTheThirdAsync(engine, screen);
        await StandIn.DoAsync(page, "move(250)");
        await IsCurrentAsync(page, "4:05");
        App.Llm.Returns(new GistOutput(
            string.Join(' ', Enumerable.Repeat("How it works when one looks at it for a second time.", 6)),
            [.. Enumerable.Range(0, 12).Select(n => new KeyPointOutput($"A new point, number {n}", n * 40, null))], "Anyone.", []));

        var id = page.Url.Split('/').Last();
        await Api.ReprocessAsync(id, Ct);

        await Expect(Current(page)).ToContainTextAsync("A new point, number 6");
        await IsCurrentAsync(page, "4:00");
        await IsWholeAsync(page);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
        await PlaysAsync(page, First, 250);
        await RunsIntoAsync(page, ("4:40", 280));
        await IsWholeAsync(page);
        Assert.Single(Player.Loads);
    }

    /// <summary>Winnow holds a place until nothing moves for some frames, and on a slow computer those take long.</summary>
    [Theory]
    [EveryEngine]
    public async Task Who_presses_Tab_right_after_Back_to_now_sees_what_has_the_focus(string engine)
    {
        var page = await PlayFromTheThirdAsync(engine, Screens.Phone);
        await ScrollToAsync(page, 2000);
        await BackToNow(page).FocusAsync();
        await RestsAsync(Entries(page).Last);
        await page.EvaluateAsync("() => { const next = requestAnimationFrame.bind(window); window.requestAnimationFrame = (then) => setTimeout(() => next(then), 100) }");

        await page.Keyboard.PressAsync("Enter");
        await Expect(Current(page).Locator(".time")).ToBeFocusedAsync();
        for (var i = 0; i < 12; i++)
        {
            await page.Keyboard.PressAsync("Tab");
        }

        await Task.Delay(1500, Ct); // longer than the place is looked for
        var ((top, bottom), seen) = (await RestsAsync(page.Locator(":focus")), await SeenAsync(page));
        Assert.False(await Current(page).Locator(".time").EvaluateAsync<bool>("e => e === document.activeElement"));
        Assert.True(bottom > seen.Top && top < seen.Bottom, $"What has the focus stands from {top:F1} to {bottom:F1}, and one sees from {seen.Top:F1} to {seen.Bottom:F1}.");
    }

    [Theory]
    [EveryEngine]
    public async Task A_gist_without_key_points_plays_and_there_is_nothing_to_go_back_to(string engine)
    {
        var id = await SeedLongAsync();
        var context = await NewContextAsync(engine, Screens.Named(Screens.Phone).Options(engine));
        await context.RouteAsync($"**/api/v1/items/{id}", async route =>
        {
            var item = JsonNode.Parse(await (await route.FetchAsync()).TextAsync())!;
            item["gist"]!["keyPoints"] = new JsonArray();
            item["gist"]!["additions"] = new JsonArray();
            await route.FulfillAsync(new() { ContentType = "application/json", Body = item.ToJsonString() });
        });
        var page = await OpenAsync(context, $"/items/{id}");

        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await AWhileAsync(page);

        await Expect(Current(page)).ToHaveCountAsync(0);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
        await ScrollToAsync(page, 300);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
    }
}
