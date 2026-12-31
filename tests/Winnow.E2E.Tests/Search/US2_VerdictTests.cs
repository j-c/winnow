using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US2: only the gists of a verdict.</summary>
public sealed class US2_VerdictTests : SearchTest
{
    private static readonly InventedGist[] Library =
    [
        new("Rye bread", Verdict: "watch"),
        new("Glaciers", Verdict: "skim"),
        new("Tides", Verdict: "skip"),
        new("Pottery", Verdict: "skip", OwnersVerdict: "watch"),
        new("Knitting"),
        new("Broken", Done: false),
        new("Telescopes", Verdict: "watch"),
    ];

    private static Task IsChosenAsync(IPage page, string name, bool yes) => Expect(Verdict(page, name)).ToHaveAttributeAsync("aria-pressed", yes ? "true" : "false");

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S1_Watch_leaves_only_the_gists_whose_row_shows_it(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenFiltersAsync(engine, screen);

        await Verdict(page, "Watch").ClickAsync();

        await ExpectTitlesAsync(page, "Telescopes", "Pottery", "Rye bread");
        await Expect(Number(page)).ToHaveTextAsync("3 gists");
        await IsChosenAsync(page, "Watch", true);
        await IsChosenAsync(page, "Skim", false);
        await Expect(Rows(page).GetByText("Watch", new() { Exact = true })).ToHaveCountAsync(3);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S2_What_I_said_counts_more_than_what_Winnow_suggests(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenFiltersAsync(engine, screen);

        await Verdict(page, "Watch").ClickAsync();
        await Expect(Rows(page).Filter(new() { HasText = "Pottery" })).ToHaveCountAsync(1);

        await Verdict(page, "Watch").ClickAsync();
        await Verdict(page, "Skip").ClickAsync();
        await ExpectTitlesAsync(page, "Tides");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S3_A_second_verdict_adds_its_gists(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenFiltersAsync(engine, screen);

        await Verdict(page, "Watch").ClickAsync();
        await Verdict(page, "Skim").ClickAsync();

        await ExpectTitlesAsync(page, "Telescopes", "Pottery", "Glaciers", "Rye bread");
        await Expect(Number(page)).ToHaveTextAsync("4 gists");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US2_S4_With_none_chosen_every_item_is_there_whatever_its_verdict(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenFiltersAsync(engine, screen);
        string[] all = [.. Library.Select(g => g.Title).Reverse()];
        await ExpectTitlesAsync(page, all);

        // One press takes a verdict away again, and "Clear" takes all of them.
        await Verdict(page, "Skim").ClickAsync();
        await ExpectTitlesAsync(page, "Glaciers");
        await Verdict(page, "Skim").ClickAsync();
        await ExpectTitlesAsync(page, all);
        await Verdict(page, "Skim").ClickAsync();
        await Verdict(page, "Skip").ClickAsync();
        await ExpectTitlesAsync(page, "Tides", "Glaciers");
        await Button(Region(page), "Clear").ClickAsync();
        await ExpectTitlesAsync(page, all);
        await IsChosenAsync(page, "Skim", false);
        await IsChosenAsync(page, "Skip", false);
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S5_A_gist_that_I_rate_differently_keeps_its_row_and_its_place_in_the_number_until_the_search_changes(string engine)
    {
        await StoreAsync([.. Library, new("Volcanoes", Verdict: "skip")]);
        var page = await OpenFiltersAsync(engine, Screens.Laptop);
        await Verdict(page, "Skip").ClickAsync();
        await ExpectTitlesAsync(page, "Volcanoes", "Tides");
        await Rows(page).Filter(new() { HasText = "Tides" }).GetByRole(AriaRole.Link).ClickAsync();

        await OpenSuggestionAsync(page);
        await Button(Gist(page).GetByRole(AriaRole.Group, new() { Name = "Verdict" }), "Watch").ClickAsync();

        var row = Rows(page).Filter(new() { HasText = "Tides" });
        await Expect(row).ToContainTextAsync("You: Watch");
        await ExpectTitlesAsync(page, "Volcanoes", "Tides");
        await Expect(Number(page)).ToHaveTextAsync("2 gists");
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Tides");

        await Verdict(page, "Skim").ClickAsync();
        await ExpectTitlesAsync(page, "Volcanoes", "Glaciers");
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Tides"); // what one reads stays, whatever the list shows
    }

    [Theory]
    [EveryEngine]
    public async Task What_was_just_typed_is_searched_for_together_with_a_verdict_that_is_pressed_right_after_it(string engine)
    {
        await StoreAsync([.. Library, new("Rye fields", Verdict: "skim")]);
        var page = await OpenFiltersAsync(engine, Screens.Phone);
        var held = await HoldAnswersAsync(page);

        await Field(page).PressSequentiallyAsync("rye");
        await Verdict(page, "Watch").ClickAsync();
        await UntilAsync(() => Task.FromResult(held.IsAsked("rye")), "the page asked");
        held.LetGo("rye");

        await ExpectTitlesAsync(page, "Rye bread");
        await Verdict(page, "Watch").ClickAsync();
        await ExpectTitlesAsync(page, "Rye fields", "Rye bread");
    }
}
