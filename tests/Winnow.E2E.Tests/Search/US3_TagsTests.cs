using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US3: only the gists of a tag, and how the tags to choose from look and behave (contracts/ui.md, "Tags").</summary>
public sealed class US3_TagsTests : SearchTest
{
    private static readonly InventedGist[] Library =
    [
        new("Rye bread", Tags: ["baking", "bread"]),
        new("Glaciers", Tags: ["ice"]),
        new("Sourdough", Tags: ["baking", "bread", "crème brûlée"]),
        new("Old one"),
        new("Buns", Tags: ["baking"]),
        new("Broken", Done: false),
    ];

    private static ILocator FindATag(IPage page) => Region(page).GetByRole(AriaRole.Textbox, new() { Name = "Find a tag" });

    /// <summary>All tags on offer with their numbers, in this order.</summary>
    private static Task ExpectOfferedAsync(IPage page, params (string Name, int Count)[] tags) =>
        Expect(Offered(page)).ToHaveTextAsync(tags.Select(t => $"{t.Name}{t.Count}, {t.Count} {(t.Count == 1 ? "gist" : "gists")}"));

    private async Task<IPage> OpenTagsAsync(string engine, string screen)
    {
        var page = await OpenFiltersAsync(engine, screen);
        await Expect(Offered(page)).Not.ToHaveCountAsync(0);
        return page;
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S1_The_tags_of_my_library_are_there_the_most_frequent_first_with_their_numbers(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenTagsAsync(engine, screen);

        await ExpectOfferedAsync(page, ("baking", 3), ("bread", 2), ("crème brûlée", 1), ("ice", 1), ("Without tags", 1));

        await FiltersButton(page).ClickAsync();
        await Expect(Offered(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S2_Typing_leaves_only_the_tags_that_fit(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenTagsAsync(engine, screen);

        await FindATag(page).PressSequentiallyAsync("CREME");
        await ExpectOfferedAsync(page, ("crème brûlée", 1)); // "Without tags" is no tag that could fit

        await FindATag(page).FillAsync("nothing like it");
        await Expect(Region(page)).ToContainTextAsync("No tag like this.");
        await Expect(Offered(page)).ToHaveCountAsync(0);

        await FindATag(page).FillAsync("b");
        await ExpectOfferedAsync(page, ("baking", 3), ("bread", 2), ("crème brûlée", 1));
        await FindATag(page).FillAsync(string.Empty);
        await Expect(Offered(page)).ToHaveCountAsync(5);
        await Expect(Rows(page)).ToHaveCountAsync(Library.Length); // what is typed there is about tags, and not about gists
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S3_Only_gists_with_the_chosen_tag_are_in_the_list(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenTagsAsync(engine, screen);

        await Offered(page, "bread").ClickAsync();

        await ExpectTitlesAsync(page, "Sourdough", "Rye bread");
        await Expect(Number(page)).ToHaveTextAsync("2 gists");
        await Expect(Offered(page, "bread")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Chosen(page)).ToHaveAccessibleNameAsync("Remove the tag bread");

        await Chosen(page).ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(Library.Length);
        await Expect(Offered(page, "bread")).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S4_A_second_tag_narrows_the_list_and_only_tags_with_a_gist_left_are_offered(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenTagsAsync(engine, screen);

        await Offered(page, "bread").ClickAsync();
        await ExpectOfferedAsync(page, ("bread", 2), ("baking", 2), ("crème brûlée", 1)); // still open, the chosen one first, and no "Without tags"

        await Offered(page, "crème brûlée").ClickAsync();
        await ExpectTitlesAsync(page, "Sourdough");
        await ExpectOfferedAsync(page, ("bread", 1), ("crème brûlée", 1), ("baking", 1)); // in the order in which they were chosen
        await Expect(Chosen(page)).ToHaveCountAsync(2);

        await Offered(page, "bread").ClickAsync();
        await ExpectOfferedAsync(page, ("crème brûlée", 1), ("baking", 1), ("bread", 1));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S5_Gists_without_tags_can_be_listed(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenTagsAsync(engine, screen);

        await Offered(page, "Without tags").ClickAsync();

        await ExpectTitlesAsync(page, "Old one"); // and not the one that failed, which has no gist
        await ExpectOfferedAsync(page, ("Without tags", 1));
        await Expect(Offered(page)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Chosen(page)).ToHaveAccessibleNameAsync("Remove “Without tags”");

        await Button(Region(page), "Clear").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(Library.Length);
        await Expect(Offered(page)).ToHaveCountAsync(5);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Many_tags_look_light_are_easy_to_press_and_show_that_there_are_more(string engine, string screen)
    {
        await StoreAsync(Enumerable.Range(0, 14).Select(n => new InventedGist($"Number {n}", Tags: [.. "abcde".Select(c => $"subject {n} {c}")])));
        var page = await OpenTagsAsync(engine, screen);

        await Expect(Offered(page)).ToHaveCountAsync(50);
        await Expect(Region(page)).ToContainTextAsync("20 more. Type to find them.");
        var sizes = await Offered(page).EvaluateAllAsync<double[][]>(
            """
            all => all.map((button) => {
                const area = button.getBoundingClientRect()
                const label = button.querySelector('.tag-label').getBoundingClientRect()
                return [area.width, area.height, label.height, area.top]
            })
            """);
        var least = screen == Screens.Phone ? 44 : 32; // with a mouse, less is enough (FR-024)
        Assert.All(sizes, size => Assert.True(size[0] >= least && size[1] >= least, $"Only {size[0]} × {size[1]} can be pressed."));
        Assert.All(sizes, size => Assert.InRange(size[2], 24, 28));
        var rows = sizes.Select(size => Math.Round(size[3])).Distinct().Order().ToList();
        Assert.All(rows.Zip(rows.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, least - 1, least + 1));

        var list = Region(page).GetByRole(AriaRole.Group, new() { Name = "Tags" });
        Assert.InRange(await list.EvaluateAsync<double>("e => e.clientHeight") / least, 3.4, 3.6); // the half row shows that there are more
        Assert.True(await list.EvaluateAsync<bool>("e => e.scrollHeight > e.clientHeight"));
        await AssertNoSidewaysScrollingAsync(page);

        await FindATag(page).FillAsync("13 e");
        await ExpectOfferedAsync(page, ("subject 13 e", 1));
        await Expect(Region(page)).Not.ToContainTextAsync("more. Type");
    }

    /// <summary>An answer takes tags away and moves others, also while one of them is held down. What the browser then sees is a press on two different places.</summary>
    [Theory]
    [EveryEngine]
    public async Task A_press_on_a_tag_counts_also_when_an_answer_comes_during_it(string engine)
    {
        await StoreAsync(new("Rye bread", Tags: ["baking"]), new("Buns", Tags: ["baking"]), new("Glaciers", Tags: ["ice", "snow"]), new("Skating", Tags: ["ice"]));
        var page = await OpenTagsAsync(engine, Screens.Laptop);
        var answers = await HoldAnswersAsync(page, "tags");
        await Offered(page, "ice").ClickAsync();
        await ExpectTitlesAsync(page, "Skating", "Glaciers");
        await ExpectOfferedAsync(page, ("ice", 2), ("baking", 2), ("snow", 1));

        await Offered(page, "snow").HoverAsync();
        await page.Mouse.DownAsync();
        await page.RunAndWaitForRequestFinishedAsync(
            () =>
            {
                answers.LetGo(string.Empty);
                return Task.CompletedTask;
            },
            new() { Predicate = request => request.Url.EndsWith("/tags/search", StringComparison.Ordinal) });
        await page.EvaluateAsync("() => new Promise((shown) => requestAnimationFrame(() => requestAnimationFrame(shown)))");
        await page.Mouse.UpAsync();

        await ExpectTitlesAsync(page, "Glaciers");
        await ExpectOfferedAsync(page, ("ice", 1), ("snow", 1));

        // Whoever lets go somewhere else has chosen nothing, and the tags go on.
        await Offered(page, "snow").HoverAsync();
        await page.Mouse.DownAsync();
        await Number(page).HoverAsync();
        await page.Mouse.UpAsync();
        await Expect(Chosen(page)).ToHaveCountAsync(2);
        await Chosen(page).Last.ClickAsync();
        await ExpectOfferedAsync(page, ("ice", 2), ("snow", 1));
    }

    [Theory]
    [EveryEngine]
    public async Task A_chosen_tag_that_no_gist_has_any_more_stays_chosen_until_I_take_it_away(string engine)
    {
        var ids = await StoreAsync(Library);
        var page = await OpenTagsAsync(engine, Screens.Laptop);
        await Offered(page, "ice").ClickAsync();
        await ExpectTitlesAsync(page, "Glaciers");

        await Api.DeleteGistAsync(ids[1], Ct);

        await ExpectTitlesAsync(page);
        await ExpectOfferedAsync(page, ("ice", 0));
        await Expect(Number(page)).ToHaveTextAsync("0 gists");
        await Chosen(page).ClickAsync();
        await ExpectOfferedAsync(page, ("baking", 3), ("bread", 2), ("crème brûlée", 1), ("Without tags", 1));
    }

    [Theory]
    [EveryEngine]
    public async Task Without_a_tag_in_the_library_only_the_verdicts_are_there(string engine)
    {
        await StoreAsync(new InventedGist("Old one"));
        var page = await OpenSearchAsync(engine, Screens.Laptop);

        await page.RunAndWaitForResponseAsync(() => FiltersButton(page).ClickAsync(), answer => answer.Url.EndsWith("/tags/search", StringComparison.Ordinal));
        await Expect(Verdict(page, "Watch")).ToBeVisibleAsync();
        await Expect(FindATag(page)).ToHaveCountAsync(0);

        await StoreAsync(new InventedGist("New one", Tags: ["baking"]));
        await page.ReloadAsync();
        await FiltersButton(page).ClickAsync();
        await Expect(FindATag(page)).ToBeVisibleAsync();
    }

    [Theory]
    [EveryEngine]
    public async Task With_the_keyboard_the_focus_goes_with_the_tag_and_never_gets_lost(string engine)
    {
        await StoreAsync(Library);
        var page = await OpenTagsAsync(engine, Screens.Laptop);

        // A chosen tag goes to the front, and the focus with it.
        await Offered(page, "ice").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await ExpectOfferedAsync(page, ("ice", 1));
        await Expect(Offered(page, "ice")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Offered(page)).ToHaveCountAsync(5);
        await Expect(Offered(page, "ice")).ToBeFocusedAsync();

        // Escape closes the filters and nothing else.
        await Offered(page, "bread").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Offered(page, "baking").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Escape");
        await Expect(Offered(page)).ToHaveCountAsync(0);
        await Expect(FiltersButton(page)).ToBeFocusedAsync();

        // One tag after the other is taken away, and then the field is next.
        await Expect(Chosen(page)).ToHaveCountAsync(2);
        await Chosen(page).First.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Chosen(page)).ToHaveAccessibleNameAsync("Remove the tag baking");
        await Expect(Chosen(page)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Chosen(page)).ToHaveCountAsync(0);
        await Expect(Field(page)).ToBeFocusedAsync();
    }
}
