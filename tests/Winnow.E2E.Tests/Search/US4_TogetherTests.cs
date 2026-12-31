using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US4: words, verdicts and tags together, and what a removal leaves.</summary>
public sealed class US4_TogetherTests : SearchTest
{
    private static readonly InventedGist[] Library =
    [
        new("Rye bread", Verdict: "watch", Tags: ["baking"]),
        new("Rye fields", Verdict: "watch", Tags: ["farming"]),
        new("Rye rolls", Verdict: "skip", Tags: ["baking"]),
        new("Buns", Verdict: "watch", Tags: ["baking"]),
        new("Rye loaves", Verdict: "watch", Tags: ["baking"]),
    ];

    private async Task<IPage> SearchForAllAsync(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, screen);
        await SetAsync(page, "rye", "Watch", "baking");
        await ExpectTitlesAsync(page, "Rye loaves", "Rye bread");
        return page;
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US4_S1_Only_gists_that_fit_everything_are_there_and_what_is_set_can_be_seen(string engine, string screen)
    {
        var page = await SearchForAllAsync(engine, screen);

        await Expect(Number(page)).ToHaveTextAsync("2 gists");
        await IsSetAsync(page, "rye", "Watch", "baking");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US4_S6_Each_can_be_removed_alone_and_Clear_removes_all(string engine, string screen)
    {
        var page = await SearchForAllAsync(engine, screen);

        await Button(Region(page), "Remove the tag baking").ClickAsync();
        await ExpectTitlesAsync(page, "Rye loaves", "Rye fields", "Rye bread");
        await Button(Region(page), "Remove the verdict Watch").ClickAsync();
        await ExpectTitlesAsync(page, "Rye loaves", "Rye rolls", "Rye fields", "Rye bread");
        await Expect(Field(page)).ToHaveValueAsync("rye");

        await SetAsync(page, "", "Watch", "baking");
        await Button(Region(page), "Clear").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(Library.Length);
        await IsNotSetAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task The_focus_stays_near_what_was_removed(string engine, string screen)
    {
        var page = await SearchForAllAsync(engine, screen);
        var next = screen == Screens.Phone ? FiltersButton(page) : Field(page); // in the field, a phone would bring its keyboard

        await Chosen(page).First.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Chosen(page)).ToHaveAccessibleNameAsync("Remove the tag baking");
        await Expect(Chosen(page)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter"); // it was the last one, so "Clear" is next
        await Expect(Button(Region(page), "Clear")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Rows(page)).ToHaveCountAsync(Library.Length);
        await Expect(next).ToBeFocusedAsync();

        await TypeAsync(page, "nothing at all");
        await Expect(page.Locator(".list-column")).ToContainTextAsync("No gist fits this search.");
        await Button(page, "Clear the search").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Rows(page)).ToHaveCountAsync(Library.Length);
        await Expect(next).ToBeFocusedAsync();
    }
}
