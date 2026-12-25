using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US3: where one is reading stays, through updates, other layouts, and Back (FR-010, FR-024, FR-028).</summary>
public sealed class US3_PlaceTests : InterfaceTest
{
    private static readonly (int Width, string Layout)[] ThroughAllLayouts =
        [(820, "tablet"), (700, "phone"), (820, "tablet"), (1440, "desktop"), (2560, "wide"), (700, "phone"), (1440, "desktop")];

    private static ILocator Point(IPage page, string text) => Gist(page).Locator(".moment").Filter(new() { HasText = text });

    private static ILocator Row(IPage page, string title) => Rows(page).Filter(new() { HasText = title });

    /// <summary>How far something is below the edge of what it scrolls in.</summary>
    private static Task<double> OffsetAsync(ILocator block) => block.EvaluateAsync<double>(
        """
        block => {
          const isPage = document.documentElement.dataset.layout === 'phone'
          const edge = isPage ? document.querySelector('.bar').getBoundingClientRect().bottom : block.closest('[data-scrolls]').getBoundingClientRect().top
          return block.getBoundingClientRect().top - edge
        }
        """);

    /// <summary>
    /// Scrolls as the owner would, so that something is this far below the edge, and rests there. A row gets its real height some frames after
    /// it came near the screen, and what is below it moves then. So one look at the place is not enough.
    /// </summary>
    private static async Task ReadAsync(ILocator block, double offset)
    {
        await Expect(block).ToBeAttachedAsync();
        await UntilAsync(
            async () =>
            {
                await block.EvaluateAsync(
                    "(block, by) => (document.documentElement.dataset.layout === 'phone' ? document.scrollingElement : block.closest('[data-scrolls]')).scrollBy(0, by)",
                    await OffsetAsync(block) - offset);
                await block.EvaluateAsync(
                    "async () => { for (let i = 0; i < 10; i++) await new Promise(done => requestAnimationFrame(done)) }");
                return Math.Abs(await OffsetAsync(block) - offset) < 1;
            },
            "the block rested at its place");
    }

    private static async Task StaysAsync(ILocator block, double offset)
    {
        var now = double.NaN;
        await UntilAsync(
            async () => Math.Abs((now = await OffsetAsync(block)) - offset) < 2,
            () => string.Create(CultureInfo.InvariantCulture, $"it was {offset} px below the edge again, instead of {now:F1} px"));
    }

    private async Task<string> SeedLongGistAsync()
    {
        StartApp();
        return await App.SeedGistAsync(
            "aaaaaaaaaaa", "How the machine works",
            additions: [.. Enumerable.Range(1, 12).Select(i => new Addition(i * 40, $"Something to see, number {i}", AdditionKind.Substance))],
            captionLines: 300, cancellationToken: Ct);
    }

    private static async Task ToWidthAsync(IPage page, int width, string layout)
    {
        await page.SetViewportSizeAsync(width, 700);
        await page.WaitForFunctionAsync("layout => document.documentElement.dataset.layout === layout", layout); // see CurrentLineAsync
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S4_The_place_in_the_gist_stays_through_all_layouts(string engine)
    {
        var id = await SeedLongGistAsync();
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await ToWidthAsync(page, 1440, "desktop");
        var block = Point(page, "Something to see, number 3");
        await ReadAsync(block, -12);

        foreach (var (width, layout) in ThroughAllLayouts)
        {
            await ToWidthAsync(page, width, layout);
            await StaysAsync(block, -12);
        }

        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S4_Words_an_unfolded_part_and_an_open_question_stay_through_all_layouts(string engine)
    {
        var id = await SeedLongGistAsync();
        await Api.RateAsync(id, "watch", Ct);
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await MarkPageAsync(page);
        await Button(Gist(page), "What this suggestion was based on").ClickAsync();
        await Words(page).ClickAsync();
        await Words(page).PressSequentiallyAsync("Half a thought");
        var basis = Gist(page).Locator(".basis .fold-content");

        foreach (var (width, layout) in ThroughAllLayouts)
        {
            await ToWidthAsync(page, width, layout);
            await Expect(Words(page)).ToHaveValueAsync("Half a thought");
            await Expect(Words(page)).ToBeFocusedAsync();
            await Expect(Words(page)).ToBeInViewportAsync();
            await Expect(basis).ToBeVisibleAsync();
        }

        await Button(Gist(page), "Delete").ClickAsync();
        var question = page.GetByRole(AriaRole.Dialog);
        await question.GetByLabel("Forget my rating as well").CheckAsync();
        foreach (var (width, layout) in ThroughAllLayouts)
        {
            await ToWidthAsync(page, width, layout);
            await Expect(question).ToBeInViewportAsync();
            await Expect(question.GetByLabel("Forget my rating as well")).ToBeCheckedAsync();
        }

        await Button(question, "Cancel").ClickAsync();
        await Expect(Words(page)).ToHaveValueAsync("Half a thought");
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine(true)]
    [EveryEngine(false)]
    public async Task US3_S4_The_field_that_is_typed_in_can_be_seen_in_a_lower_window_too(string engine, bool hasScrolled)
    {
        const int Lower = 600; // anything lower would be a phone
        var id = await SeedLongGistAsync();
        await Api.RateAsync(id, "watch", Ct);
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await Expect(Words(page)).ToBeVisibleAsync();
        if (hasScrolled)
        {
            await page.SetViewportSizeAsync(700, Lower + 50); // narrower, so that the field is further down
            await page.WaitForFunctionAsync("() => document.documentElement.dataset.layout === 'phone'");
            await Words(page).EvaluateAsync("e => e.scrollIntoView({ block: 'end' })");
            Assert.True(await page.EvaluateAsync<bool>("() => document.scrollingElement.scrollTop > 0"), "The gist was not scrolled.");
        }

        await Words(page).ClickAsync();
        await Words(page).PressSequentiallyAsync("Half a thought");
        var end = await Words(page).EvaluateAsync<double>("e => e.getBoundingClientRect().bottom");
        Assert.True(end > Lower, $"The field ends at {end} px and would be seen anyway.");

        foreach (var (width, layout) in ThroughAllLayouts)
        {
            await page.SetViewportSizeAsync(width, Lower);
            await page.WaitForFunctionAsync("layout => document.documentElement.dataset.layout === layout", layout);
            await Expect(Words(page)).ToBeInViewportAsync(new() { Ratio = 0.9f });
            await Expect(Words(page)).ToBeFocusedAsync();
            await Expect(Words(page)).ToHaveValueAsync("Half a thought");
        }
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S4_The_line_read_in_the_transcript_on_a_narrow_window_is_there_in_its_column(string engine)
    {
        var id = await SeedLongGistAsync();
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await ToWidthAsync(page, 700, "phone");
        await Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Transcript") }).ClickAsync();
        var line = page.Locator(".transcript li").Filter(new() { HasText = "sentence number 150" });
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(300);
        await ReadAsync(line, -5);

        await ToWidthAsync(page, 1440, "desktop");

        await Expect(page.Locator(".transcript-column li")).ToHaveCountAsync(300);
        await Expect(line).ToBeInViewportAsync();
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task What_is_being_read_does_not_move_when_something_above_it_changes(string engine, string screen)
    {
        var id = await SeedLongGistAsync();
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        var block = Point(page, "Something to see, number 2");
        await ReadAsync(block, -10);
        App.Llm.ReturnsVerdict("watch", string.Join(' ', Enumerable.Repeat("There is far more to see here than anybody could say.", 5)));

        await Api.SuggestAgainAsync(id, Ct);

        await Expect(Gist(page)).ToContainTextAsync("than anybody could say.");
        await StaysAsync(block, -10);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Scrolling_right_after_a_gist_has_opened_is_not_undone(string engine, string screen)
    {
        var id = await SeedLongGistAsync();

        var page = await ScrollAsSoonAsThereAsync(engine, screen, $"/items/{id}", ".gist-column .moment", "Something to see, number 2");

        Assert.Equal(-10, await OffsetAsync(Point(page, "Something to see, number 2")), 2d);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Scrolling_as_soon_as_the_library_is_there_is_not_undone(string engine, string screen)
    {
        StartApp();
        await App.SeedDoneItemsAsync(40, cancellationToken: Ct);

        // While a page is busy, it hears only late how large its parts are.
        const string LateSizes =
            """
            window.ResizeObserver = class extends ResizeObserver {
              constructor(tell) {
                let isFirst = true
                super((...sizes) => { isFirst ? setTimeout(() => tell(...sizes), 100) : tell(...sizes); isFirst = false })
              }
            }
            """;
        var page = await ScrollAsSoonAsThereAsync(engine, screen, "/", ".list-column .row", "Seeded video 0000030", LateSizes);

        Assert.Equal(-10, await OffsetAsync(Row(page, "Seeded video 0000030")), 2d);
    }

    /// <summary>
    /// Opens a page and scrolls 10 px into a block in the same moment in which it appears. In the page, because from outside nobody is quick
    /// enough.
    /// </summary>
    private async Task<IPage> ScrollAsSoonAsThereAsync(string engine, string screen, string path, string blocks, string text, string first = "")
    {
        var context = await NewContextAsync(engine, Screens.Named(screen).Options(engine, ColorScheme.Light));
        await context.AddInitScriptAsync(
            $$"""
            {{first}}
            new MutationObserver((_, observer) => {
              const block = [...document.querySelectorAll('{{blocks}}')].find(e => e.textContent.includes('{{text}}'))
              if (!block) return
              observer.disconnect()
              const isPage = document.documentElement.dataset.layout === 'phone'
              const scroller = isPage ? document.scrollingElement : block.closest('[data-scrolls]')
              const edge = isPage ? document.querySelector('.bar').getBoundingClientRect().bottom : scroller.getBoundingClientRect().top
              scroller.scrollBy(0, block.getBoundingClientRect().top - edge + 10)
              let frames = 0
              const next = () => ++frames < 20 ? requestAnimationFrame(next) : window.hasSettled = true
              next()
            }).observe(document, { childList: true, subtree: true })
            """);
        var page = await OpenAsync(context, path);
        await page.WaitForFunctionAsync("() => window.hasSettled");
        return page;
    }

    public static TheoryData<string, string, string> WaysBack()
    {
        TheoryData<string, string, string> all = [];
        foreach (var engine in Browsers.Chosen)
        {
            all.Add(engine, Screens.Phone, "Back");
            all.Add(engine, Screens.Phone, "the bar");
            all.Add(engine, Screens.Phone, "over the Taste page");
            all.Add(engine, Screens.Laptop, "over the Taste page");
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(WaysBack))]
    public async Task US3_S6_Going_back_leads_to_the_same_place_in_the_library_also_when_something_new_came_in(string engine, string screen, string way)
    {
        App.Captions.For("aaaaaaaaaaa", Captions("The new one"));
        App.Llm.Returns(GistOutput());
        StartApp();
        await App.SeedDoneItemsAsync(120, cancellationToken: Ct);
        var page = await OpenAsync(engine, screen);
        await Expect(Rows(page)).ToHaveCountAsync(50);
        await Rows(page).Last.ScrollIntoViewIfNeededAsync();
        await Expect(Rows(page)).ToHaveCountAsync(100);
        var row = Row(page, "Seeded video 0000060");
        await ReadAsync(row, 40);

        await row.GetByRole(AriaRole.Link).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/items/"));
        var bar = page.GetByRole(AriaRole.Banner);
        if (screen == Screens.Phone)
        {
            await Expect(row).ToBeHiddenAsync();
            Assert.Equal(0, await page.EvaluateAsync<int>("Math.round(document.scrollingElement.scrollTop)")); // the gist starts at its top
        }

        await Api.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct);
        await Expect(Rows(page).First).ToContainTextAsync("The new one", new() { UseInnerText = false });
        switch (way)
        {
            case "Back":
                await page.EvaluateAsync("history.back()");
                break;
            case "the bar":
                await bar.GetByRole(AriaRole.Link, new() { Name = "Library" }).ClickAsync();
                break;
            default:
                await bar.GetByRole(AriaRole.Link, new() { Name = "Taste" }).ClickAsync();
                await Expect(page).ToHaveURLAsync(Address + "/taste");
                await bar.GetByRole(AriaRole.Link, new() { Name = "Winnow" }).ClickAsync();
                break;
        }

        await Expect(page).ToHaveURLAsync(Address + "/");
        await StaysAsync(row, 40);
        await Expect(Rows(page)).ToHaveCountAsync(101);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task A_new_item_does_not_move_the_library_that_is_being_read(string engine, string screen)
    {
        App.Captions.For("aaaaaaaaaaa", Captions("The new one"));
        App.Llm.Returns(GistOutput());
        StartApp();
        await App.SeedDoneItemsAsync(40, cancellationToken: Ct);
        var page = await OpenAsync(engine, screen);
        var row = Row(page, "Seeded video 0000020");
        await ReadAsync(row, 40);

        await Api.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct);

        await Expect(Rows(page).First).ToContainTextAsync("Suggestion", new() { UseInnerText = false });
        await Expect(Rows(page)).ToHaveCountAsync(41);
        await StaysAsync(row, 40);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US3_S7_The_address_of_a_gist_opens_it_in_a_new_tab_and_after_reloading(string engine, string screen)
    {
        var id = await SeedLongGistAsync();
        await App.SeedGistAsync("bbbbbbbbbbb", "The other one", additions: [], cancellationToken: Ct);
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("How the machine works");

        await page.ReloadAsync();
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("How the machine works");

        // With the line that a key point leads to.
        var tab = await OpenAsync(page.Context, $"/items/{id}#t1500");
        await Expect(Gist(tab).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("How the machine works");
        var line = await CurrentLineAsync(tab);
        await Expect(line).ToContainTextAsync("sentence number 150");
        await Expect(line).ToBeInViewportAsync();
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task FR028_Back_and_forward_lead_through_everything_as_it_was_visited(string engine, string screen)
    {
        StartApp();
        var first = await App.SeedGistAsync("aaaaaaaaaaa", "The first gist", additions: [], cancellationToken: Ct);
        var second = await App.SeedGistAsync("bbbbbbbbbbb", "The second gist", additions: [], cancellationToken: Ct);
        var page = await OpenAsync(engine, screen);
        await MarkPageAsync(page);
        var bar = page.GetByRole(AriaRole.Banner);
        await Row(page, "The first gist").GetByRole(AriaRole.Link).ClickAsync();
        if (screen == Screens.Phone)
        {
            await bar.GetByRole(AriaRole.Link, new() { Name = "Library" }).ClickAsync();
        }

        await Row(page, "The second gist").GetByRole(AriaRole.Link).ClickAsync();
        await bar.GetByRole(AriaRole.Link, new() { Name = "Taste" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/taste");

        string[] visited = screen == Screens.Phone
            ? ["/", $"/items/{first}", "/", $"/items/{second}", "/taste"]
            : ["/", $"/items/{first}", $"/items/{second}", "/taste"];
        foreach (var (address, step) in visited.Reverse().Skip(1).Select(a => (a, "back")).Concat(visited.Skip(1).Select(a => (a, "forward"))))
        {
            await page.EvaluateAsync($"history.{step}()");
            await Expect(page).ToHaveURLAsync(Address + address);
            if (address.StartsWith("/items/", StringComparison.Ordinal))
            {
                await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(address.EndsWith(first, StringComparison.Ordinal) ? "The first gist" : "The second gist");
            }
            else if (address == "/")
            {
                await Expect(Rows(page).First).ToBeVisibleAsync();
            }
        }

        await AssertNotReloadedAsync(page);
    }
}
