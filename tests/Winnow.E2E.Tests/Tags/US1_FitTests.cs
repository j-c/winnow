using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Tags;

/// <summary>Spec 005 US1: however long the tags are, the closed line stays small (SC-001, SC-002, FR-026).</summary>
public sealed class US1_FitTests : TagsTest
{
    private static readonly string[] Long =
        ["wwwwwwwww mmmmmmmmm wwwwwwwwww", "donaudampfschifffahrtsgesellsc", "clockwork restoration workshop", "mmmmmmmmm wwwwwwwww mmmmmmmmmm", "longdistance walking histories"];

    private static readonly string[] MostlyShort = ["rye", "donaudampfschifffahrtsgesellsc", "wwwwwwwww mmmmmmmmm wwwwwwwwww", "ovens", "baking"];

    [Theory]
    [EveryEngine(360, "phone")]
    [EveryEngine(768, "tablet")]
    [EveryEngine(1280, "desktop")]
    [EveryEngine(1440, "desktop")]
    [EveryEngine(2560, "wide")]
    public async Task SC002_The_closed_line_has_at_most_two_rows_and_the_page_never_scrolls_sideways(string engine, int width, string layout)
    {
        var screen = width == 360 ? Screens.Named(Screens.Phone) : Screens.Window(width, layout);
        var id = await SeedAsync(Long, closeCall: true);
        var other = await App.SeedGistAsync("bbbbbbbbbbb", "Another", tags: MostlyShort, verdict: null, cancellationToken: Ct);
        var single = await App.SeedGistAsync("ccccccccccc", "One tag", tags: Long[..1], closeCall: true, verdict: "skip", cancellationToken: Ct);
        foreach (var (gist, tags) in new[] { (id, Long), (other, MostlyShort), (single, Long[..1]) })
        {
            var page = await OpenGistAsync(engine, screen, gist);
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-layout", layout);
            await Expect(Tags(page).GetByRole(AriaRole.Listitem).First).ToBeVisibleAsync();

            var places = await PlacesAsync(page);
            var shown = await page.Locator(".tag").CountAsync();
            Assert.InRange(shown, 1, 5);
            Assert.InRange(Rows(places), 1, 2);
            await ShowsAsync(page, tags[..shown], tags.Length - shown);
            await AssertNoSidewaysScrollingAsync(page);
            var line = (await PlacesAsync(page, ".suggestion-words"))[0];
            Assert.All(places, p => Assert.True(p[0] >= line[0] - 1 && p[2] <= line[2] + 1, $"{p[0]}–{p[2]} is not in the line, which is {line[0]}–{line[2]}"));

            // What stands in the first row has one middle.
            var pills = await PlacesAsync(page, ".suggestion-words .pill");
            Assert.All(places.Where(p => pills.Length > 0 && p[1] < pills[0][3] - 1), p => Assert.Equal((pills[0][1] + pills[0][3]) / 2, (p[1] + p[3]) / 2, 1f));

            // Open, all of them are there, on as many rows as they need.
            await OpenSuggestionAsync(page);
            await ShowsAsync(page, tags, 0);
            await AssertNoSidewaysScrollingAsync(page);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task On_a_narrow_phone_one_long_tag_is_shown_and_cut_and_the_others_are_counted(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedAsync(Long, closeCall: true));

        await ShowsAsync(page, Long[..1], 4);

        var tag = page.Locator(".tag");
        Assert.Equal("ellipsis", await tag.EvaluateAsync<string>("e => getComputedStyle(e).textOverflow"));
        Assert.True(await tag.EvaluateAsync<bool>("e => e.scrollWidth > e.clientWidth"), "The test needs a tag that is too long for the line.");
        await Expect(Tags(page).GetByText("+4", new() { Exact = true })).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory]
    [EveryEngine]
    public async Task The_number_of_tags_follows_a_turned_phone(string engine)
    {
        string[] tags = ["home baked rye", "sourdough and yeast", "wood fired ovens", "milling", "baking"];
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedAsync(tags, closeCall: true));
        await Expect(Tags(page).GetByRole(AriaRole.Listitem).First).ToBeVisibleAsync();
        var upright = await page.Locator(".tag").CountAsync();
        Assert.InRange(upright, 1, 2);

        await page.SetViewportSizeAsync(740, 360);
        await ShowsAsync(page, tags[..3], 2);

        await page.SetViewportSizeAsync(360, 740);
        await ShowsAsync(page, tags[..upright], 5 - upright);
        Assert.InRange(Rows(await PlacesAsync(page)), 1, 2);
    }

    [Theory]
    [EveryEngine]
    public async Task The_number_of_tags_follows_the_window(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Window(1440, "desktop"), await SeedAsync());
        await ShowsAsync(page, Five[..4], 1);

        await page.SetViewportSizeAsync(800, 900);
        await ShowsAsync(page, Five[..3], 2);

        await page.SetViewportSizeAsync(2560, 1080);
        await ShowsAsync(page, Five, 0);
    }

    [Theory]
    [EveryEngine]
    public async Task SC001_On_a_small_phone_the_verdict_and_the_tags_are_seen_without_scrolling(string engine)
    {
        var id = await SeedAsync(title: "How to bake a rye bread at home that stays fresh for a whole week, with only flour");
        var page = await OpenGistAsync(engine, new Screen("small phone", 360, 640, "phone", Touch: true), id);
        await ShowsAsync(page, Five[..3], 2);

        // Three lines, or more with a wide font of the system, which leaves less room for what is below.
        var lines = await Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 }).EvaluateAsync<double>("e => e.clientHeight / parseFloat(getComputedStyle(e).lineHeight)");
        Assert.True(lines > 2.9, $"The test needs a title of three lines, and this one has {lines}.");
        foreach (var place in await PlacesAsync(page))
        {
            Assert.InRange(place[3], 0, 640);
        }
    }
}
