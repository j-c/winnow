using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US4: the strip beside a gist on a tablet, and the list over the page (contracts/ui.md, "The strip on a tablet").</summary>
public sealed class US4_StripTests : SearchTest
{
    private static IEnumerable<InventedGist> Library() =>
        Others(20).Concat(Enumerable.Range(1, 25).Select(n => new InventedGist($"Rye loaf {n:D2}", Verdict: n > 20 ? "skip" : "watch")));

    private static ILocator Strip(IPage page) => page.Locator(".strip > ul").GetByRole(AriaRole.Link);

    private static ILocator Opener(IPage page) => page.Locator(".strip-button");

    private static ILocator Dialog(IPage page) => page.GetByRole(AriaRole.Dialog, new() { Name = "Library" });

    private static ILocator Title(IPage page) => Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 });

    [Theory]
    [EveryEngine]
    public async Task US4_S4_The_strip_has_only_what_was_found_and_shows_that_it_is_not_everything(string engine)
    {
        await StoreAsync(Library());
        var page = await OpenSearchAsync(engine, Screens.Tablet);
        await SetAsync(page, "rye", "Watch");
        await Expect(Rows(page)).ToHaveCountAsync(20);

        await Rows(page).First.GetByRole(AriaRole.Link).ClickAsync();

        await Expect(Strip(page)).ToHaveCountAsync(20);
        await Expect(Opener(page)).ToHaveAccessibleNameAsync("Show the list, 20 gists found");
        await Expect(Opener(page)).ToHaveTextAsync("20");
        await Expect(Opener(page).Locator("circle")).ToHaveCountAsync(1); // the magnifying glass

        // Ten gists one after the other (SC-006): the strip and the search stay.
        for (var n = 0; n < 10; n++)
        {
            await Strip(page).Nth(n).ClickAsync();
            await Expect(Title(page)).ToHaveTextAsync($"Rye loaf {20 - n:D2}");
            await Expect(Strip(page).Nth(n)).ToHaveAttributeAsync("aria-current", "page");
            await Expect(Strip(page)).ToHaveCountAsync(20);
        }

        await page.ReloadAsync();
        await Expect(Strip(page)).ToHaveCountAsync(20);
        await Expect(Opener(page)).ToHaveTextAsync("20");
    }

    [Theory]
    [EveryEngine]
    public async Task The_search_can_be_changed_and_ended_in_the_list_over_the_page(string engine)
    {
        var ids = await StoreAsync(Library());
        var page = await OpenAsync(engine, Screens.Tablet, $"/items/{ids[^1]}");
        await Expect(Opener(page)).ToHaveAccessibleNameAsync("Show the list");
        await Expect(Opener(page)).ToHaveTextAsync(string.Empty);
        var strip = page.Locator(".list-column");
        await strip.EvaluateAsync("e => { e.scrollTop = 400 }");

        await Opener(page).ClickAsync();
        await SetAsync(page, "rye", "Skip");
        await Expect(Rows(Dialog(page))).ToHaveCountAsync(5);
        await Expect(Strip(page)).ToHaveCountAsync(5);
        await UntilAsync(async () => await ScrolledAsync(strip) == 0, "another list began at its top");
        await Expect(Title(page)).ToHaveTextAsync("Rye loaf 25"); // the open gist is not touched

        // Escape belongs to the field while something is in it, and then to the dialog.
        await Field(page).FocusAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(Field(page)).ToHaveValueAsync(string.Empty);
        await Expect(Dialog(page)).ToBeVisibleAsync();
        await TypeAsync(page, "nothing at all");
        await Expect(Strip(page)).ToHaveCountAsync(0);
        await Button(Dialog(page), "Close").ClickAsync();
        await Expect(Opener(page)).ToHaveAccessibleNameAsync("Show the list, 0 gists found");

        await Opener(page).ClickAsync();
        await Button(Region(page), "Clear").ClickAsync();
        await Rows(Dialog(page)).First.GetByRole(AriaRole.Link).ClickAsync();
        await Expect(Dialog(page)).ToHaveCountAsync(0);
        await Expect(Strip(page)).ToHaveCountAsync(45);
        await Expect(Opener(page)).ToHaveAccessibleNameAsync("Show the list");
    }

    private static ILocator Rows(ILocator within) => within.Locator(".row");
}
