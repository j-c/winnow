using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US6: a row that does not show what I searched for says where it is.</summary>
public sealed class US6_WhyTests : SearchTest
{
    private const string Long = "Thin air lets the dough rise much faster than at the sea, so the second rise takes half of the time, and <b>rye</b> needs a cooler place to keep its taste until the evening.";

    private static readonly InventedGist[] Library =
    [
        new("Baking in the mountains", KeyPoints: [new(Long, 0, null), new("Two", 200, null), new("Three", 400, null)]),
        new("Rye bread", Tags: ["rye"]),
        new("Grains of the north", Tags: ["farming", "rye fields"]),
        new("Tides"),
    ];

    private static ILocator Row(IPage page, string title) => Rows(page).Filter(new() { HasText = title });

    private static ILocator Why(IPage page, string title) => Row(page, title).Locator(".row-why");

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US6_S1_A_row_that_does_not_show_the_word_has_a_line_with_the_tag_or_the_text(string engine, string screen)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, screen);
        await TypeAsync(page, "rye");
        await ExpectTitlesAsync(page, "Grains of the north", "Rye bread", "Baking in the mountains");

        await Expect(Why(page, "Grains of the north")).ToHaveTextAsync("Tag: rye fields");
        await Expect(Why(page, "Grains of the north").Locator("mark")).ToHaveTextAsync("rye");
        await Expect(Why(page, "Baking in the mountains")).ToContainTextAsync("time, and <b>rye</b> needs"); // the text as it is, and no markup of it
        await Expect(Why(page, "Baking in the mountains").Locator("mark")).ToHaveTextAsync("rye");
        await Expect(Why(page, "Baking in the mountains").Locator("b")).ToHaveCountAsync(0);

        var mark = Why(page, "Grains of the north").Locator("mark");
        Assert.True(await mark.EvaluateAsync<int>("e => +getComputedStyle(e).fontWeight") >= 600, "It is marked by its colour alone.");
        Assert.NotEqual("rgba(0, 0, 0, 0)", await mark.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S2_A_row_whose_title_and_channel_have_all_words_looks_as_always(string engine)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        var row = Row(page, "Rye bread");
        await Expect(row).ToBeVisibleAsync();
        var before = await row.InnerHTMLAsync();

        await TypeAsync(page, "rye kitchen");
        await Expect(Number(page)).ToHaveTextAsync("3 gists");

        Assert.Equal(before, await row.InnerHTMLAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S3_Without_words_no_row_has_such_a_line(string engine)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        await SetAsync(page, "rye", tag: "farming");
        await Expect(page.Locator(".row-why")).ToHaveCountAsync(1);

        await TypeAsync(page, "");
        await ExpectTitlesAsync(page, "Grains of the north");
        await Expect(page.Locator(".row-why")).ToHaveCountAsync(0);
        await Button(Region(page), "Clear").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(4);
        await Expect(page.Locator(".row-why")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task It_has_two_lines_at_most_and_the_word_can_be_seen_also_on_the_narrowest_screen(string engine)
    {
        await StoreAsync(Library);
        var page = await OpenSearchAsync(engine, new Screen("narrow phone", 320, 640, "phone", Touch: true));
        await TypeAsync(page, "rye");
        var line = Why(page, "Baking in the mountains");
        await Expect(line).ToBeVisibleAsync();

        var (lines, isSeen) = (
            await line.EvaluateAsync<double>("e => e.clientHeight / parseFloat(getComputedStyle(e).lineHeight)"),
            await line.EvaluateAsync<bool>("e => { const [box, mark] = [e, e.querySelector('mark')].map(x => x.getBoundingClientRect()); return mark.bottom <= box.bottom + 1 && mark.right <= box.right + 1 }"));
        Assert.InRange(lines, 0.9, 2.1);
        Assert.True(isSeen, "The found word is cut off.");
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task It_stays_when_the_row_changes(string engine)
    {
        await StoreAsync([new("Baking in the mountains", Tldr: "With rye.", Verdict: "watch")]);
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        await TypeAsync(page, "rye");
        await Expect(Why(page, "Baking")).ToHaveTextAsync("With rye.");
        await Rows(page).GetByRole(AriaRole.Link).ClickAsync();

        await OpenSuggestionAsync(page);
        await Button(Gist(page).GetByRole(AriaRole.Group, new() { Name = "Verdict" }), "Skip").ClickAsync();

        await Expect(Row(page, "Baking")).ToContainTextAsync("You: Skip");
        await Expect(Why(page, "Baking")).ToHaveTextAsync("With rye.");
    }
}
