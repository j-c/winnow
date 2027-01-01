using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.E2E.Tests.Interface;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>
/// The base of the tests of the search on the screen (009). Every library in them is invented (FR-026), and what is waited for is always a
/// state of the page, never a time.
/// </summary>
public abstract class SearchTest : InterfaceTest
{
    /// <summary>A small phone, on which SC-008 is measured.</summary>
    protected static readonly Screen SmallPhone = new("small phone", 360, 640, "phone", Touch: true);

    private int _stored;

    /// <summary>Puts gists into the library, oldest first. More can follow, which are newer.</summary>
    protected async Task<IReadOnlyList<string>> StoreAsync(params IEnumerable<InventedGist> gists)
    {
        StartApp();
        var ids = await App.StoreAsync(gists, _stored + 1, Ct);
        _stored += ids.Count;
        return ids;
    }

    /// <summary>Gists that no test searches for, and more of them than the page loads at once.</summary>
    protected static IEnumerable<InventedGist> Others(int count = 60) => Enumerable.Range(1, count).Select(n => new InventedGist($"Another one, number {n}", "Some channel"));

    /// <summary>The library, whose search is always there. Its filters are closed.</summary>
    protected Task<IPage> OpenSearchAsync(string engine, string screen, string path = "/") => OpenSearchAsync(engine, Screens.Named(screen), path);

    protected async Task<IPage> OpenSearchAsync(string engine, Screen screen, string path = "/")
    {
        var page = await OpenAsync(engine, screen, path);
        await Expect(Rows(page)).Not.ToHaveCountAsync(0);
        await Expect(Field(page)).ToBeVisibleAsync();
        return page;
    }

    /// <summary>The library with the filters open.</summary>
    protected async Task<IPage> OpenFiltersAsync(string engine, string screen)
    {
        var page = await OpenSearchAsync(engine, screen);
        await FiltersButton(page).ClickAsync();
        await Expect(Verdict(page, "Watch")).ToBeVisibleAsync();
        return page;
    }

    /// <summary>The button beside the field.</summary>
    protected static ILocator FiltersButton(IPage page) => Button(Region(page), "Filters");

    /// <summary>The list with the search at its top. On a phone the field for a link stands above it.</summary>
    protected static ILocator WholeList(IPage page) => page.Locator(".list-column .library-list");

    /// <summary>The whole search above the list.</summary>
    protected static ILocator Region(IPage page) => page.Locator(".list-column").GetByRole(AriaRole.Search, new() { Name = "Search your gists" });

    protected static ILocator Field(IPage page) => Region(page).GetByRole(AriaRole.Textbox, new() { Name = "Search your gists" });

    /// <summary>The line that says how many were found.</summary>
    protected static ILocator Number(IPage page) => Region(page).Locator(".search-set p");

    /// <summary>
    /// Waits until the answer to the first search is there. On a phone the list then goes to its start, and a test that has looked before that
    /// where a button is would press something else.
    /// </summary>
    protected static Task IsAnsweredAsync(IPage page) => Expect(Number(page)).ToHaveTextAsync(new Regex("^\\d+ gists?"));

    /// <summary>Types it in place of what is there, letter by letter.</summary>
    protected static async Task TypeAsync(IPage page, string words)
    {
        await Field(page).FillAsync(string.Empty);
        await Field(page).PressSequentiallyAsync(words);
    }

    protected static ILocator Verdict(IPage page, string name) => Button(Region(page).GetByRole(AriaRole.Group, new() { Name = "Verdict" }), name);

    /// <summary>The tags to choose from, once the filters are open, and "Without tags".</summary>
    protected static ILocator Offered(IPage page) => Region(page).GetByRole(AriaRole.Group, new() { Name = "Tags" }).GetByRole(AriaRole.Button);

    protected static ILocator Offered(IPage page, string name) => Offered(page).Filter(new() { Has = page.GetByText(name, new() { Exact = true }) });

    /// <summary>
    /// What is chosen, in the line that says how many were found. A press takes one away. Verdicts are only there while the filters are closed.
    /// </summary>
    protected static ILocator Chosen(IPage page) => Region(page).GetByRole(AriaRole.List, new() { Name = "Chosen filters" }).GetByRole(AriaRole.Button);

    /// <summary>Sets these words, and chooses a verdict and a tag. The filters are closed again.</summary>
    protected static async Task SetAsync(IPage page, string words, string? verdict = null, string? tag = null)
    {
        await TypeAsync(page, words);
        if (verdict is null && tag is null)
        {
            return;
        }

        if (words.Length > 0)
        {
            await IsAnsweredAsync(page);
        }

        await FiltersButton(page).ClickAsync();
        if (verdict is not null)
        {
            await Verdict(page, verdict).ClickAsync();
        }

        if (tag is not null)
        {
            await Offered(page, tag).ClickAsync();
        }

        await FiltersButton(page).ClickAsync();
        await Expect(Verdict(page, "Watch")).ToHaveCountAsync(0);
    }

    /// <summary>The page shows that exactly this is set, with the filters closed.</summary>
    protected static async Task IsSetAsync(IPage page, string words, string verdict, string tag)
    {
        await Expect(Field(page)).ToHaveValueAsync(words);
        await Expect(FiltersButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Chosen(page)).ToHaveTextAsync([verdict, tag]);
    }

    protected static async Task IsNotSetAsync(IPage page)
    {
        await Expect(Field(page)).ToHaveValueAsync(string.Empty);
        await Expect(Region(page).GetByRole(AriaRole.Button, new() { Pressed = true })).ToHaveCountAsync(0);
        await Expect(Region(page).Locator(".search-set")).ToHaveCountAsync(0);
    }

    /// <summary>The titles of all rows, in this order.</summary>
    protected static Task ExpectTitlesAsync(IPage page, params string[] titles) =>
        titles.Length == 0 ? Expect(Rows(page)).ToHaveCountAsync(0) : Expect(Rows(page).Locator(".row-link")).ToHaveTextAsync(titles);

    /// <summary>
    /// From now on, answers to searches wait until the test lets them go. What is asked for is known by its words, as the page sent them.
    /// </summary>
    protected static async Task<HeldAnswers> HoldAnswersAsync(IPage page, string about = "items")
    {
        var held = new HeldAnswers();
        await page.RouteAsync($"**/api/v1/{about}/search", held.HoldAsync);
        return held;
    }

    protected sealed class HeldAnswers
    {
        private readonly ConcurrentDictionary<string, TaskCompletionSource> _asked = new(StringComparer.Ordinal);

        public bool IsAsked(string words) => _asked.ContainsKey(words);

        /// <summary>Lets the answer for these words go. The page may not want it any more.</summary>
        public void LetGo(string words) => _asked[words].TrySetResult();

        internal async Task HoldAsync(IRoute route)
        {
            var words = JsonDocument.Parse(route.Request.PostData!).RootElement.GetProperty("words").GetString()!;
            await _asked.GetOrAdd(words, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
            try
            {
                await route.ContinueAsync();
            }
            catch (PlaywrightException)
            {
                // The page gave it up, or is closed.
            }
        }
    }
}
