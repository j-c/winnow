using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US5: a mistyped word finds what is spelt similarly, and it is always clear that it is only similar.</summary>
public sealed class US5_SimilarTests : SearchTest
{
    private static readonly InventedGist[] Library =
    [
        new("Glacier walks", Verdict: "watch", Tags: ["ice"]),
        new("Glaicer lakes", Verdict: "skip", Tags: ["ice", "water"]),
        new("Tides"),
        new("Glacier caves", Verdict: "watch", Tags: ["ice"]),
        new("Glaicer maps", Verdict: "watch"),
    ];

    private static ILocator Heading(IPage page, string text) => page.Locator(".list-column").GetByRole(AriaRole.Heading, new() { Name = text, Exact = true });

    private static ILocator ShowSimilar(IPage page) => Button(page, "Show 2 with a similar spelling");

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S1_A_mistyped_word_finds_the_gist_and_says_that_it_is_only_similar(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, screen);

        await TypeAsync(page, "galciers");

        await ExpectTitlesAsync(page, "Glacier caves", "Glacier walks");
        await Expect(Heading(page, "Nothing fits exactly. Similar spelling:")).ToBeVisibleAsync();
        await Expect(Number(page)).ToHaveTextAsync("2 gists with a similar spelling");
        await Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Show") })).ToHaveCountAsync(0);
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S2_Exact_ones_come_alone_and_the_similar_ones_when_I_want_them(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, screen);
        await TypeAsync(page, "glacier");
        await ExpectTitlesAsync(page, "Glacier caves", "Glacier walks");
        await Expect(Number(page)).ToHaveTextAsync("2 gists");
        await Expect(Heading(page, "Similar spelling")).ToHaveCountAsync(0);

        await ShowSimilar(page).ClickAsync();

        await ExpectTitlesAsync(page, "Glacier caves", "Glacier walks", "Glaicer maps", "Glaicer lakes");
        await Expect(Heading(page, "Similar spelling")).ToBeFocusedAsync();
        await Expect(Number(page)).ToHaveTextAsync("2 gists, 2 with a similar spelling");
        await Expect(ShowSimilar(page)).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Videos with a similar spelling" }).Locator(".row")).ToHaveCountAsync(2);

        await page.ReloadAsync();
        await ExpectTitlesAsync(page, "Glacier caves", "Glacier walks", "Glaicer maps", "Glaicer lakes");

        // They go with the next change of the search, and do not come back with the old one.
        await FiltersButton(page).ClickAsync();
        await Verdict(page, "Watch").ClickAsync();
        await ExpectTitlesAsync(page, "Glacier caves", "Glacier walks");
        await Expect(Button(page, "Show 1 with a similar spelling")).ToBeVisibleAsync();
        await Verdict(page, "Watch").ClickAsync();
        await Expect(ShowSimilar(page)).ToBeVisibleAsync();
        await ExpectTitlesAsync(page, "Glacier caves", "Glacier walks");
    }

    [Theory]
    [EveryEngine]
    public async Task US5_S3_A_word_that_is_spelt_correctly_has_nothing_similar_among_its_results(string engine)
    {
        await StoreAsync(Enumerable.Range(1, 130).Select(n => new InventedGist(n % 2 == 0 ? $"Glacier {n}" : $"Glaicer {n}")));
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        await TypeAsync(page, "glacier");
        await Expect(Number(page)).ToHaveTextAsync("65 gists");
        await Expect(Button(page, "Show 65 with a similar spelling")).ToHaveCountAsync(0); // there are older ones first
        Assert.DoesNotContain(await Rows(page).Locator(".row-link").AllTextContentsAsync(), t => t.Contains("Glaicer", StringComparison.Ordinal));

        await Rows(page).Last.ScrollIntoViewIfNeededAsync();
        await Expect(Rows(page)).ToHaveCountAsync(65);
        await Button(page, "Show 65 with a similar spelling").ClickAsync();

        await Expect(Rows(page).Nth(65)).ToContainTextAsync("Glaicer 129");
        await Rows(page).Last.ScrollIntoViewIfNeededAsync();
        await Expect(Rows(page)).ToHaveCountAsync(130);
        Assert.Equal(130, (await Rows(page).Locator(".row-link").AllTextContentsAsync()).Distinct().Count());
    }

    [Theory]
    [EveryEngine]
    public async Task US5_S4_A_word_of_three_letters_finds_nothing_similar(string engine)
    {
        await StoreAsync([new("Rye bread"), new("Rys bread")]);
        var page = await OpenSearchAsync(engine, Screens.Laptop);

        await TypeAsync(page, "rye");
        await ExpectTitlesAsync(page, "Rye bread");
        await Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Show") })).ToHaveCountAsync(0);

        await TypeAsync(page, "ryx");
        await Expect(page.Locator(".list-column")).ToContainTextAsync("No gist fits this search.");
        await Expect(Number(page)).ToHaveTextAsync("0 gists");
    }

    [Theory]
    [EveryEngine]
    public async Task The_tags_are_those_of_what_the_list_shows(string engine)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        await TypeAsync(page, "glacier");
        await IsAnsweredAsync(page);
        await FiltersButton(page).ClickAsync();
        await Expect(Offered(page)).ToHaveTextAsync(["ice2, 2 gists"]);

        await ShowSimilar(page).ClickAsync();
        await Expect(Offered(page)).ToHaveTextAsync(["ice3, 3 gists", "water1, 1 gist", "Without tags1, 1 gist"]);
    }

    [Theory]
    [EveryEngine]
    public async Task The_strip_has_them_after_the_exact_ones_and_says_so_when_there_are_no_others(string engine)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, Screens.Tablet);
        var strip = page.Locator(".strip > ul").GetByRole(AriaRole.Link).Locator("img");
        var opener = page.Locator(".strip-button");
        await TypeAsync(page, "galciers");
        await ExpectTitlesAsync(page, "Glacier caves", "Glacier walks");
        await Rows(page).First.GetByRole(AriaRole.Link).ClickAsync();

        await Expect(strip).ToHaveCountAsync(2);
        await Expect(opener).ToHaveAccessibleNameAsync("Show the list, 2 gists with a similar spelling");
        await Expect(opener).ToHaveTextAsync("2");

        await opener.ClickAsync();
        await TypeAsync(page, "glacier");
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Show 2 with a similar spelling" }).ClickAsync();
        await Expect(strip).ToHaveCountAsync(4);
        Assert.Equal(["Glacier caves", "Glacier walks", "Glaicer maps", "Glaicer lakes"], await strip.EvaluateAllAsync<string[]>("all => all.map(i => i.alt)"));
        await Expect(opener).ToHaveAccessibleNameAsync("Show the list, 2 gists found");
    }
}
