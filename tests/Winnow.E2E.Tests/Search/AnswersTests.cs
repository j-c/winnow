using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Search;

/// <summary>009: the answers to a search, whenever they come and whether they come, and what is said about them.</summary>
public sealed class AnswersTests : SearchTest
{
    /// <summary>Everything that is said politely from now on.</summary>
    private static async Task<Func<Task<string[]>>> ListenAsync(IPage page)
    {
        await Messages(page).First.EvaluateAsync(
            "e => { window.said = []; new MutationObserver(() => e.textContent && window.said.push(e.textContent)).observe(e, { childList: true, characterData: true, subtree: true }) }");
        return () => page.EvaluateAsync<string[]>("window.said");
    }

    /// <summary>Lets the answer go, and waits until the page has it and could have shown it.</summary>
    private static async Task AnswerAsync(IPage page, HeldAnswers held, string words)
    {
        await page.RunAndWaitForRequestFinishedAsync(
            () =>
            {
                held.LetGo(words);
                return Task.CompletedTask;
            },
            new() { Predicate = request => request.Url.EndsWith("/items/search", StringComparison.Ordinal) });
        await page.EvaluateAsync("() => new Promise((shown) => requestAnimationFrame(() => requestAnimationFrame(shown)))");
    }

    [Theory]
    [EveryEngine]
    public async Task An_older_answer_never_replaces_a_newer_one(string engine)
    {
        await StoreAsync(new("Rye bread"), new("Ryegrass and clover"));
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        var held = await HoldAnswersAsync(page);

        await TypeAsync(page, "rye");
        await UntilAsync(() => Task.FromResult(held.IsAsked("rye")), "the page asked for rye");
        await Field(page).PressSequentiallyAsync(" bread");
        await UntilAsync(() => Task.FromResult(held.IsAsked("rye bread")), "the page asked for rye bread");
        held.LetGo("rye bread");
        await ExpectTitlesAsync(page, "Rye bread");

        held.LetGo("rye");
        await Field(page).FillAsync("clover"); // by the time that this one is there, the old one would have been as well
        await UntilAsync(() => Task.FromResult(held.IsAsked("clover")), "the page asked for clover");
        await ExpectTitlesAsync(page, "Rye bread");
        held.LetGo("clover");
        await ExpectTitlesAsync(page, "Ryegrass and clover");
    }

    [Theory]
    [EveryEngine]
    public async Task Until_an_answer_is_there_the_earlier_rows_stay_and_after_a_second_the_page_says_that_it_loads(string engine)
    {
        await StoreAsync(new("Rye bread"), new("Tides"));
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        var held = await HoldAnswersAsync(page);

        await TypeAsync(page, "rye");
        await Expect(Number(page)).ToHaveTextAsync("Loading…");
        await ExpectTitlesAsync(page, "Tides", "Rye bread");
        held.LetGo("rye");
        await Expect(Number(page)).ToHaveTextAsync("1 gist");
        await ExpectTitlesAsync(page, "Rye bread");

        await Field(page).FillAsync("tides");
        await Expect(Number(page)).ToHaveTextAsync("Loading…");
        await ExpectTitlesAsync(page, "Rye bread");
        held.LetGo("tides");
        await ExpectTitlesAsync(page, "Tides");

        // After emptying the field the library is there, and that is what stays then.
        await TypeAsync(page, "bread");
        await Expect(Number(page)).ToHaveTextAsync("Loading…");
        await ExpectTitlesAsync(page, "Tides", "Rye bread");
        held.LetGo("bread");
        await ExpectTitlesAsync(page, "Rye bread");
    }

    /// <summary>On a phone the list goes to its start with the answer, and everywhere its rows are others. Neither may happen under a finger.</summary>
    [Theory]
    [EveryEngine(Screens.Phone, "Filters")]
    [EveryEngine(Screens.Phone, "a gist")]
    [EveryEngine(Screens.Laptop, "a gist")]
    public async Task A_press_counts_also_when_the_answer_comes_during_it(string engine, string screen, string on)
    {
        await StoreAsync([.. Others(10), new("Rye bread"), new("Tides")]);
        var page = await OpenSearchAsync(engine, screen);
        var held = await HoldAnswersAsync(page);
        await TypeAsync(page, "rye");
        await UntilAsync(() => Task.FromResult(held.IsAsked("rye")), "the page asked for rye");

        await (on == "Filters" ? FiltersButton(page) : Rows(page).First.Locator(".row-link")).HoverAsync();
        await page.Mouse.DownAsync();
        await AnswerAsync(page, held, "rye");
        Assert.Equal(12, await Rows(page).CountAsync()); // as long as it is held down
        await page.Mouse.UpAsync();

        await (on == "Filters"
            ? Expect(Verdict(page, "Watch")).ToBeVisibleAsync()
            : Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Tides"));
        if (on == "Filters" || screen == Screens.Laptop)
        {
            await ExpectTitlesAsync(page, "Rye bread");
        }
    }

    /// <summary>A finger is gone before its click comes, and one that scrolls has none. Only Chromium can be told what a finger does.</summary>
    [Theory]
    [EveryEngine(Only = "chromium")]
    public async Task With_a_finger_too_the_answer_comes_after_the_press_and_also_when_it_scrolls_instead(string engine)
    {
        await StoreAsync([.. Others(40), new("Rye bread"), new("Tides")]);
        var page = await OpenSearchAsync(engine, Screens.Phone);
        var held = await HoldAnswersAsync(page);
        var chromium = await page.Context.NewCDPSessionAsync(page);
        await TypeAsync(page, "rye");
        await UntilAsync(() => Task.FromResult(held.IsAsked("rye")), "the page asked for rye");
        var button = (await FiltersButton(page).BoundingBoxAsync())!;
        var (x, y) = (button.X + (button.Width / 2), button.Y + (button.Height / 2));

        await TouchAsync("touchStart", y);
        await AnswerAsync(page, held, "rye");
        await TouchAsync("touchEnd");

        await Expect(Verdict(page, "Watch")).ToBeVisibleAsync();
        await ExpectTitlesAsync(page, "Rye bread");

        await TypeAsync(page, "another");
        await UntilAsync(() => Task.FromResult(held.IsAsked("another")), "the page asked for another");
        await TouchAsync("touchStart", 400);
        for (var to = 390; to >= 300; to -= 10)
        {
            await TouchAsync("touchMove", to);
        }

        await AnswerAsync(page, held, "another");
        await Expect(Number(page)).ToHaveTextAsync("40 gists"); // although the finger is still there
        await TouchAsync("touchEnd");

        Task TouchAsync(string what, double? at = null) => chromium.SendAsync(
            "Input.dispatchTouchEvent",
            new() { ["type"] = what, ["touchPoints"] = at is null ? Array.Empty<object>() : new object[] { new { x, y = at } } });
    }

    [Theory]
    [EveryEngine]
    public async Task A_search_that_did_not_work_says_so_and_can_be_tried_again_with_the_same_words(string engine)
    {
        Expected.AddRange(["Failed to load resource", "/items/search"]);
        await StoreAsync(new("Rye bread"), new("Tides"));
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        await page.RouteAsync("**/api/v1/items/search", route => route.AbortAsync());

        await TypeAsync(page, "rye");
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("The search did not work. Winnow cannot be reached.");
        await ExpectTitlesAsync(page);
        await Expect(Field(page)).ToHaveValueAsync("rye");

        await page.UnrouteAsync("**/api/v1/items/search");
        await Button(page, "Try again").ClickAsync();
        await ExpectTitlesAsync(page, "Rye bread");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Expect(Field(page)).ToHaveValueAsync("rye");
    }

    [Theory]
    [EveryEngine]
    public async Task The_focus_stays_in_the_field_and_going_back_does_not_go_through_the_letters(string engine)
    {
        await StoreAsync(new("Rye bread"), new("Tides"));
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        var steps = await page.EvaluateAsync<int>("history.length");

        await TypeAsync(page, "rye");
        await ExpectTitlesAsync(page, "Rye bread");
        await Expect(Field(page)).ToBeFocusedAsync();
        Assert.Equal(steps, await page.EvaluateAsync<int>("history.length"));
        Assert.Equal(Address + "/", page.Url);
        Assert.DoesNotContain("rye", await page.TitleAsync(), StringComparison.OrdinalIgnoreCase);

        await Rows(page).GetByRole(AriaRole.Link).ClickAsync();
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Rye bread");
        await page.GoBackAsync();
        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(Field(page)).ToHaveValueAsync("rye");
        await ExpectTitlesAsync(page, "Rye bread");
    }

    [Theory]
    [EveryEngine]
    public async Task The_number_is_said_once_when_the_owner_has_stopped_typing(string engine)
    {
        await StoreAsync(new("Rye bread"), new("Ryegrass and clover"), new("Tides"));
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        var said = await ListenAsync(page);

        await TypeAsync(page, "rye");
        await UntilAsync(async () => (await said()).Length > 0, "something was said");
        await TypeAsync(page, "zeppelin");
        await UntilAsync(async () => (await said()).Length > 1, "something else was said");
        await TypeAsync(page, "tides");
        await UntilAsync(async () => (await said()).Length > 2, "a third thing was said");

        Assert.Equal(["2 gists", "No gist fits this search.", "1 gist"], await said());
    }

    /// <summary>
    /// The keyboard of an Android phone puts together every word before it hands it over, and says so with these events. A list that waited for
    /// the end of the word would not change while typing.
    /// </summary>
    [Theory]
    [EveryEngine]
    public async Task The_list_changes_while_a_keyboard_is_still_putting_a_word_together(string engine)
    {
        await StoreAsync(new("Rye bread"), new("Tides"));
        var page = await OpenSearchAsync(engine, Screens.Phone);

        await Field(page).DispatchEventAsync("compositionstart");
        await Field(page).PressSequentiallyAsync("ry");

        await ExpectTitlesAsync(page, "Rye bread");
    }

    [Theory]
    [EveryEngine]
    public async Task An_answer_that_comes_while_a_gist_is_read_on_a_phone_does_not_move_it(string engine)
    {
        await StoreAsync([.. Others(20), new("Rye bread", Tldr: string.Join(' ', Enumerable.Repeat("A long story about bread.", 80)))]);
        var page = await OpenSearchAsync(engine, Screens.Phone);
        var held = await HoldAnswersAsync(page);
        await TypeAsync(page, "rye");
        await UntilAsync(() => Task.FromResult(held.IsAsked("rye")), "the page asked for rye");

        await Rows(page).First.GetByRole(AriaRole.Link).ClickAsync();
        var tldr = Gist(page).GetByText("A long story about bread.").First;
        await ReadAsync(tldr, -200);
        var answer = page.WaitForResponseAsync("**/api/v1/items/search");
        held.LetGo("rye");
        await (await answer).FinishedAsync();
        await StaysAsync(tldr, -200);

        await page.GoBackAsync();
        await ExpectTitlesAsync(page, "Rye bread");
        await StaysAsync(WholeList(page), 0);
    }
}
