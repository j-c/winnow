using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US1: the one row that is always there, the filters that are not, and a phone, whose keyboard needs room.</summary>
public sealed class US1_RowTests : SearchTest
{
    /// <summary>About as high as the keyboard of a phone. No browser of the tests has one.</summary>
    private const int Keyboard = 270;

    /// <summary>The row of the search stands under the bar, with nothing of the list behind it.</summary>
    private static Task IsUnderTheBarAsync(IPage page) => StaysAsync(WholeList(page), 0);

    private static ILocator Row(IPage page) => Region(page).Locator(".search-head");

    private static async Task<int> WholeRowsInSightAsync(IPage page)
    {
        var height = page.ViewportSize!.Height;
        var boxes = await Task.WhenAll((await Rows(page).AllAsync()).Take(10).Select(row => row.BoundingBoxAsync()));
        return boxes.Count(box => box!.Y + box.Height <= height + 1);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S9_The_field_is_always_there_and_one_button_opens_and_closes_the_filters(string engine, string screen)
    {
        await StoreAsync([.. Others(39), new("Rye bread", Tags: ["baking"])]);
        var page = await OpenSearchAsync(engine, screen);
        await Expect(Field(page)).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(FiltersButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Verdict(page, "Watch")).ToHaveCountAsync(0);
        await Expect(Offered(page)).ToHaveCountAsync(0);

        await Rows(page).Nth(30).ScrollIntoViewIfNeededAsync();
        await Expect(Rows(page).First).Not.ToBeInViewportAsync();
        await StaysAsync(Row(page), 0);

        await FiltersButton(page).ClickAsync(); // they are at the top of the list, so one sees that too
        await Expect(FiltersButton(page)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Verdict(page, "Watch")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(Offered(page, "baking")).ToBeInViewportAsync(new() { Ratio = 1 });
        await IsUnderTheBarAsync(page);

        await FiltersButton(page).ClickAsync();
        await Expect(FiltersButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Verdict(page, "Watch")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Open_filters_that_were_scrolled_away_come_back_with_a_press(string engine, string screen)
    {
        await StoreAsync(Others(40));
        var page = await OpenFiltersAsync(engine, screen);
        await Rows(page).Nth(30).ScrollIntoViewIfNeededAsync();
        await Expect(Verdict(page, "Watch")).Not.ToBeInViewportAsync();

        await FiltersButton(page).ClickAsync();

        await Expect(Verdict(page, "Watch")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(FiltersButton(page)).ToHaveAttributeAsync("aria-expanded", "true");
        await IsUnderTheBarAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task What_is_chosen_can_be_seen_and_taken_away_while_the_filters_are_closed(string engine, string screen)
    {
        await StoreAsync([new("Buns", Verdict: "watch"), new("Rye bread", Verdict: "watch", Tags: ["baking"]), .. Others(20)]);
        var page = await OpenFiltersAsync(engine, screen);
        await Verdict(page, "Watch").ClickAsync();
        await Offered(page, "baking").ClickAsync();
        await ExpectTitlesAsync(page, "Rye bread");
        await Expect(Chosen(page)).ToHaveTextAsync(["baking"]); // the button of the verdict says it already

        await FiltersButton(page).ClickAsync();
        await Expect(Chosen(page)).ToHaveTextAsync(["Watch", "baking"]);
        const string Dot = "e => getComputedStyle(e, '::after').content !== 'none'";
        Assert.True(await FiltersButton(page).Locator(".face").EvaluateAsync<bool>(Dot));

        await Button(Region(page), "Remove the tag baking").ClickAsync();
        await ExpectTitlesAsync(page, "Rye bread", "Buns");
        await Button(Region(page), "Remove the verdict Watch").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(22);
        Assert.False(await FiltersButton(page).Locator(".face").EvaluateAsync<bool>(Dot));
    }

    /// <summary>
    /// The page is short then. If it got shorter when the field loses the focus, the button would be somewhere else before the press is over.
    /// </summary>
    [Theory]
    [EveryEngine]
    public async Task With_a_few_gists_too_the_filters_open_with_a_press_right_after_typing(string engine)
    {
        await StoreAsync([new("Tides"), new("Rye bread"), new("Pottery")]);
        var page = await OpenSearchAsync(engine, Screens.Phone);
        await TypeAsync(page, "rye");
        await Expect(Number(page)).ToHaveTextAsync("1 gist");
        await IsUnderTheBarAsync(page);
        await Field(page).FillAsync(string.Empty);
        await ExpectTitlesAsync(page, "Pottery", "Rye bread", "Tides");
        await IsUnderTheBarAsync(page);

        await FiltersButton(page).ClickAsync();

        await Expect(Verdict(page, "Watch")).ToBeInViewportAsync(new() { Ratio = 1 });
        await IsUnderTheBarAsync(page);
    }

    /// <summary>FR-024: they look small everywhere, and on a touch screen they are as easy to hit as everything else.</summary>
    [Theory]
    [EveryEngine(Screens.Phone, 44)]
    [EveryEngine(Screens.Laptop, 32)]
    public async Task The_controls_look_small_and_are_easy_to_press(string engine, string screen, int least)
    {
        await StoreAsync(new InventedGist("Rye bread", Verdict: "watch", Tags: ["baking"]));
        var page = await OpenFiltersAsync(engine, screen);
        await Field(page).FillAsync("rye");
        await Expect(Number(page)).ToHaveTextAsync("1 gist");

        foreach (var control in await Region(page).Locator("button, input").AllAsync())
        {
            var area = (await control.BoundingBoxAsync())!;
            Assert.True(area.Width >= least - 0.1 && area.Height >= least - 0.1, $"Only {area.Width} × {area.Height} can be pressed.");
        }

        foreach (var face in await Region(page).Locator(".face").AllAsync())
        {
            Assert.InRange((await face.BoundingBoxAsync())!.Height, 25.9, 32.1);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task While_typing_the_search_is_directly_under_the_bar_whether_much_or_little_is_found(string engine)
    {
        await StoreAsync([new("Tides"), .. Others(40)]);
        var page = await OpenSearchAsync(engine, SmallPhone);

        foreach (var (words, number) in new[] { ("another", "40 gists"), ("tides", "1 gist"), ("zeppelin", "0 gists"), ("another", "40 gists") })
        {
            await TypeAsync(page, words);
            await Expect(Number(page)).ToHaveTextAsync(number);
            await IsUnderTheBarAsync(page);
        }

        // The field for a link is one move of the finger away.
        await page.EvaluateAsync("scrollTo(0, 0)");
        await Expect(page.GetByLabel("Paste a YouTube link")).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory]
    [EveryEngine]
    public async Task The_first_result_can_be_seen_above_the_keyboard(string engine)
    {
        await StoreAsync([new("Tides", Channel: "Harbour Radio"), .. Others(5)]);
        var page = await OpenSearchAsync(engine, SmallPhone);

        await TypeAsync(page, "tides");
        await ExpectTitlesAsync(page, "Tides");
        await IsUnderTheBarAsync(page);

        var channel = (await Rows(page).GetByText("Harbour Radio").BoundingBoxAsync())!;
        Assert.InRange(channel.Y + channel.Height, 0, SmallPhone.Height - Keyboard);
    }

    [Theory]
    [EveryEngine]
    public async Task SC008_The_search_takes_one_low_row_and_open_filters_leave_a_whole_gist(string engine)
    {
        await StoreAsync([.. Others(12), .. Enumerable.Range(1, 8).Select(n => new InventedGist($"Rye loaf {n}", Tags: ["baking", $"long name {n}"]))]);
        var page = await OpenAsync(engine, SmallPhone);
        await Expect(Rows(page)).ToHaveCountAsync(20);

        var list = (await page.Locator(".library-list").BoundingBoxAsync())!;
        var first = (await Rows(page).First.BoundingBoxAsync())!;
        Assert.InRange(first.Y - list.Y, 0, 50);
        Assert.InRange(await WholeRowsInSightAsync(page), 3, 10);

        await FiltersButton(page).ClickAsync();
        await Expect(Offered(page, "baking")).ToBeVisibleAsync();
        await page.EvaluateAsync("scrollTo(0, 0)"); // also with the field for a link above it
        Assert.InRange(await WholeRowsInSightAsync(page), 1, 10);
    }

    [Theory]
    [EveryEngine]
    public async Task After_clearing_the_focus_is_on_a_button_so_that_no_keyboard_is_in_the_way(string engine)
    {
        await StoreAsync([new("Tides"), .. Others(20)]);
        var page = await OpenSearchAsync(engine, Screens.Phone);

        foreach (var (words, found, button) in new[] { ("tides", "1 gist", "Clear"), ("zeppelin", "0 gists", "Clear the search") })
        {
            await TypeAsync(page, words);
            await Expect(Number(page)).ToHaveTextAsync(found);
            await Button(page, button).ClickAsync();
            await Expect(Rows(page)).ToHaveCountAsync(21);
            await Expect(FiltersButton(page)).ToBeFocusedAsync();
            await IsUnderTheBarAsync(page);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task The_search_key_of_the_keyboard_puts_the_keyboard_away_and_keeps_the_results(string engine)
    {
        await StoreAsync([new("Tides"), .. Others(20)]);
        var page = await OpenSearchAsync(engine, Screens.Phone);

        await TypeAsync(page, "tides");
        await Field(page).PressAsync("Enter");

        await Expect(Field(page)).Not.ToBeFocusedAsync();
        await ExpectTitlesAsync(page, "Tides");
    }
}
