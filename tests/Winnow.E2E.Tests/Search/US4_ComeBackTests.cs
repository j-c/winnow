using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US4: a search lasts until the owner ends it, and belongs to its tab (FR-017, FR-019, FR-022).</summary>
public sealed class US4_ComeBackTests : SearchTest
{
    private const int Results = 24;

    /// <summary>
    /// More results than fit on any screen, among gists that do not fit. Only words, verdict and tag together find that many, so the number of
    /// rows says that the last answer is there.
    /// </summary>
    private static IEnumerable<InventedGist> Library() =>
    [
        .. Others(30),
        new("Rye fields", Verdict: "watch", Tags: ["farming"]),
        new("Rye crackers", Verdict: "skip", Tags: ["baking"]),
        .. Enumerable.Range(1, Results).Select(n => new InventedGist($"Rye loaf {n:D2}", Verdict: "watch", Tags: ["baking"])),
    ];

    private static ILocator Row(IPage page, int number) => Rows(page).Filter(new() { HasText = $"Rye loaf {number:D2}" });

    private static ILocator Title(IPage page) => Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 });

    private async Task<IPage> SearchForRyeAsync(string engine, Screen screen)
    {
        await StoreAsync(Library());
        var page = await OpenSearchAsync(engine, screen);
        await SetAsync(page, "rye", "Watch", "baking");
        await Expect(Rows(page)).ToHaveCountAsync(Results);
        return page;
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S2_On_a_phone_the_results_are_at_the_same_place_after_each_of_ten_gists(string engine)
    {
        var page = await SearchForRyeAsync(engine, Screens.Named(Screens.Phone));
        await MarkPageAsync(page);

        for (var number = 20; number > 10; number--)
        {
            await ReadAsync(Row(page, number), 60);
            await Row(page, number).GetByRole(AriaRole.Link).ClickAsync();
            await Expect(Title(page)).ToHaveTextAsync($"Rye loaf {number:D2}");
            await page.GoBackAsync();
            await StaysAsync(Row(page, number), 60);
        }

        await Expect(Rows(page)).ToHaveCountAsync(Results);
        await IsSetAsync(page, "rye", "Watch", "baking");
        await AssertNotReloadedAsync(page);
    }

    /// <summary>The gist is there and gone again before the browser has drawn it, and its page is short: the browser goes to the top for it.</summary>
    [Theory]
    [EveryEngine]
    public async Task On_a_phone_the_place_is_kept_even_if_I_go_back_at_once(string engine)
    {
        var page = await SearchForRyeAsync(engine, Screens.Named(Screens.Phone));

        for (var number = 20; number > 10; number--)
        {
            await ReadAsync(Row(page, number), 60);
            await Row(page, number).GetByRole(AriaRole.Link).EvaluateAsync(
                """
                async link => {
                  // Tasks come between two frames, and timers would wait longer.
                  const { port1, port2 } = new MessageChannel()
                  const until = async (isSo) => { while (!isSo()) await new Promise(done => { port1.onmessage = done; port2.postMessage(0) }) }
                  link.click()
                  await until(() => document.querySelector('.gist-column h1'))
                  history.back()
                  await until(() => link.getClientRects().length > 0)
                }
                """);
            await page.EvaluateAsync("async () => { for (let i = 0; i < 10; i++) await new Promise(done => requestAnimationFrame(done)) }");
            await StaysAsync(Row(page, number), 60);
        }
    }

    [Theory]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US4_S3_Beside_the_list_ten_gists_can_be_read_and_the_list_stays_as_it_is(string engine, string screen)
    {
        var page = await SearchForRyeAsync(engine, Screens.Named(screen));
        var list = page.Locator(".list-column");
        await ReadAsync(Row(page, 20), 10);

        for (var number = 20; number > 10; number--)
        {
            var place = await ClickInAsync(list, Row(page, number).GetByRole(AriaRole.Link));
            await Expect(Title(page)).ToHaveTextAsync($"Rye loaf {number:D2}");
            Assert.Equal(place, await ScrolledAsync(list));
        }

        await Expect(Rows(page)).ToHaveCountAsync(Results);
        await IsSetAsync(page, "rye", "Watch", "baking");
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S5_The_search_is_still_set_in_another_layout_and_after_loading_again(string engine)
    {
        var page = await SearchForRyeAsync(engine, Screens.Window(1440, "desktop"));

        foreach (var (width, layout) in new[] { (800, "tablet"), (500, "phone"), (2500, "wide"), (1440, "desktop") })
        {
            await page.SetViewportSizeAsync(width, 900);
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-layout", layout);
            await Expect(Rows(page)).ToHaveCountAsync(Results);
            await IsSetAsync(page, "rye", "Watch", "baking");

            await page.ReloadAsync();
            await Expect(Rows(page)).ToHaveCountAsync(Results);
            await IsSetAsync(page, "rye", "Watch", "baking");
        }

        // Turned while choosing a tag, one goes on choosing.
        await FiltersButton(page).ClickAsync();
        foreach (var (width, layout) in new[] { (800, "tablet"), (500, "phone") })
        {
            await page.SetViewportSizeAsync(width, 900);
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-layout", layout);
            await Expect(FiltersButton(page)).ToHaveAttributeAsync("aria-expanded", "true");
            await Expect(Offered(page, "baking")).ToBeVisibleAsync();
        }
    }

    [Theory]
    [EveryEngine]
    public async Task Going_back_does_not_go_through_what_was_typed(string engine)
    {
        await StoreAsync(Library());
        var page = await OpenAsync(engine, Screens.Laptop, "/settings/system");
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Winnow" }).ClickAsync();
        await SetAsync(page, "rye", "Watch", "baking");
        await Expect(Rows(page)).ToHaveCountAsync(Results);

        await page.GoBackAsync();
        await Expect(page).ToHaveURLAsync($"{Address}/settings/system");
    }

    [Theory]
    [EveryEngine]
    public async Task A_gist_in_a_new_tab_is_there_without_the_search(string engine)
    {
        var page = await SearchForRyeAsync(engine, Screens.Named(Screens.Laptop));

        var tab = await page.Context.RunAndWaitForPageAsync(() => Row(page, 20).GetByRole(AriaRole.Link).ClickAsync(new() { Button = MouseButton.Middle }));

        await Expect(Title(tab)).ToHaveTextAsync("Rye loaf 20");
        await Expect(Rows(tab).First).ToBeVisibleAsync();
        await IsNotSetAsync(tab);
        await IsSetAsync(page, "rye", "Watch", "baking");
    }

    [Theory]
    [EveryEngine]
    public async Task A_row_that_does_not_fit_any_more_is_gone_after_loading_again(string engine)
    {
        var ids = await StoreAsync(new InventedGist("Rye bread", Verdict: "watch"), new InventedGist("Rye rolls", Verdict: "watch"));
        var page = await OpenFiltersAsync(engine, Screens.Laptop);
        await Verdict(page, "Watch").ClickAsync();
        await ExpectTitlesAsync(page, "Rye rolls", "Rye bread");
        await Rows(page).First.GetByRole(AriaRole.Link).ClickAsync();
        await OpenSuggestionAsync(page);
        await Button(Gist(page).GetByRole(AriaRole.Group, new() { Name = "Verdict" }), "Skip").ClickAsync();
        await Expect(Rows(page).First).ToContainTextAsync("You: Skip");
        await ExpectTitlesAsync(page, "Rye rolls", "Rye bread");

        await page.ReloadAsync();

        await ExpectTitlesAsync(page, "Rye bread");
        await Expect(Number(page)).ToHaveTextAsync("1 gist");
        await Expect(page).ToHaveURLAsync($"{Address}/items/{ids[1]}");
        await Expect(Title(page)).ToHaveTextAsync("Rye rolls");
    }

    [Theory]
    [EveryEngine]
    public async Task Nothing_of_the_search_is_left_after_signing_out(string engine)
    {
        App.WithFormsSignIn();
        await StoreAsync(Library());
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
        var page = await context.NewPageAsync();
        await page.GotoAsync("/");
        await SignInAsync(page);
        await SetAsync(page, "rye", "Watch", "baking");
        await Expect(Rows(page)).ToHaveCountAsync(Results);
        const string kept = "() => JSON.stringify([{ ...sessionStorage }, { ...localStorage }])";
        Assert.Contains("rye", await page.EvaluateAsync<string>(kept));

        await Button(page.GetByRole(AriaRole.Banner), "Sign out").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Signed out" })).ToBeVisibleAsync();
        Assert.DoesNotContain("rye", await page.EvaluateAsync<string>(kept));

        await page.GetByRole(AriaRole.Link, new() { Name = "Sign in again" }).ClickAsync();
        await SignInAsync(page);
        await Expect(Rows(page).First).ToBeVisibleAsync();
        await IsNotSetAsync(page);
    }
}
