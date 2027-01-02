using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US6: what a screen reader is told, and what somebody sees who changes the display.</summary>
public sealed class US6_ScreenReaderTests : InterfaceTest
{
    public US6_ScreenReaderTests() => Player = new StandIn();

    private static ILocator Title(IPage page) => page.Locator("#content h1");

    private static ILocator Link(IPage page, string name) => page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    private static Task<string> FocusedAsync(IPage page) => page.EvaluateAsync<string>("document.activeElement.textContent.trim()");

    private async Task<(string First, string Second)> SeedTwoAsync()
    {
        StartApp();
        var second = await App.SeedGistAsync("bbbbbbbbbbb", "The second", additions: [], cancellationToken: Ct);
        var first = await App.SeedGistAsync("aaaaaaaaaaa", "The first", additions: [], cancellationToken: Ct);
        return (first, second);
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S2_A_gist_chosen_in_the_list_is_said_and_the_focus_stays_for_the_next_choice(string engine)
    {
        await SeedTwoAsync();
        var page = await OpenAsync(engine, Screens.Laptop);
        await Expect(page).ToHaveTitleAsync("Winnow");
        foreach (var name in new[] { "The first", "The second" })
        {
            await Link(page, name).FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Expect(page).ToHaveTitleAsync("W · " + name);
            await Expect(Messages(page)).ToHaveTextAsync(name);
            await Expect(Link(page, name)).ToBeFocusedAsync();
            await Expect(Link(page, name)).ToHaveAttributeAsync("aria-current", "page");
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    public async Task US6_S2_On_another_page_the_focus_is_on_its_heading_and_the_tab_has_its_name(string engine, string screen)
    {
        var (first, _) = await SeedTwoAsync();
        await Api.RateAsync(first, "skip", Ct);
        var page = await OpenAsync(engine, screen);
        await Expect(Rows(page)).ToHaveCountAsync(2);
        Assert.Equal("BODY", await page.EvaluateAsync<string>("document.activeElement.tagName")); // a first visit starts at the beginning
        if (screen != Screens.Laptop)
        {
            await Link(page, "The first").ClickAsync(); // here the list gives way to the gist
            await Expect(Title(page)).ToBeFocusedAsync();
            await Expect(page).ToHaveTitleAsync("W · The first");
            await Expect(Title(page)).ToHaveTextAsync("The first");
        }

        // A phone starts the settings with the list of groups, larger screens with the first group, under the tabs of all (spec 010). The
        // tabs keep the focus for the next choice (below), so a larger screen reaches the ratings here only on a phone.
        (ILocator Way, string Heading, string Title)[] toSystem = screen == Screens.Phone
            ? [
                (Link(page, "Settings"), "Settings", "W · Settings"),
                (page.GetByRole(AriaRole.Link, new() { NameRegex = new("^Ratings") }), "Ratings", "W · Ratings"),
                (page.GetByText("Correct or remove").First, "Your rating", "W · Your rating"),
                (Link(page, "Back to your ratings"), "Ratings", "W · Ratings"),
                (Link(page, "All settings"), "Settings", "W · Settings"),
                (page.GetByRole(AriaRole.Link, new() { NameRegex = new("^System") }), "System", "W · System"),
            ]
            : [(Link(page, "Settings"), "System", "W · System")];
        (ILocator Way, string Heading, string Title)[] visits =
        [
            .. toSystem,
            (Link(page, "Check"), "Does it help?", "W · Does it help?"),
            (Link(page, "Back to the settings"), "System", "W · System"),
            (Link(page, "Check"), "Does it help?", "W · Does it help?"),
            (Link(page, "Winnow"), screen == Screens.Phone ? "Library" : "Choose a gist", "Winnow"),
        ];
        foreach (var (way, heading, title) in visits)
        {
            await way.ClickAsync();
            await Expect(page).ToHaveTitleAsync(title);
            await Expect(Title(page)).ToHaveTextAsync(heading);
            await Expect(Title(page)).ToBeFocusedAsync();
        }

        await page.EvaluateAsync("history.back()");
        await Expect(page).ToHaveTitleAsync("W · Does it help?");
        await Expect(Title(page)).ToBeFocusedAsync();
        Assert.Equal("Does it help?", await FocusedAsync(page));
    }

    /// <summary>Spec 010: in the tabs above a group of the settings, as in the list of gists, the focus stays for the next choice.</summary>
    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    public async Task US6_S2_In_the_tabs_of_the_settings_the_focus_stays_and_the_heading_is_said(string engine, string screen)
    {
        StartApp();
        var page = await OpenAsync(engine, screen, "/settings/system");
        var groups = page.GetByRole(AriaRole.Navigation, new() { Name = "Settings" });
        await Expect(groups.GetByRole(AriaRole.Link, new() { Name = "System" })).ToHaveAttributeAsync("aria-current", "page");

        await groups.GetByRole(AriaRole.Link, new() { Name = "Ratings" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page).ToHaveTitleAsync("W · Ratings");
        await Expect(Title(page)).ToHaveTextAsync("Ratings");
        await Expect(Messages(page)).ToHaveTextAsync("Ratings");
        await Expect(groups.GetByRole(AriaRole.Link, new() { Name = "Ratings" })).ToBeFocusedAsync();
        await Expect(groups.GetByRole(AriaRole.Link, new() { Name = "Ratings" })).ToHaveAttributeAsync("aria-current", "page");
    }

    /// <summary>The server stores a suggestion a moment before it says that it is finished, and an answer can fall in between.</summary>
    [Theory]
    [EveryEngine]
    public async Task A_suggestion_that_is_there_already_is_not_said_to_be_made(string engine)
    {
        var (first, _) = await SeedTwoAsync();
        var page = await OpenAsync(engine, Screens.Laptop, "/items/" + first);
        await page.RouteAsync($"**/api/v1/items/{first}/suggestion", async route =>
        {
            var answer = JsonNode.Parse(await Api.GetStringAsync($"/api/v1/items/{first}", Ct))!;
            answer["gist"]!["suggestionState"] = "pending";
            answer["gist"]!["suggestion"]!["id"] = "another";
            await route.FulfillAsync(new() { Status = 202, ContentType = "application/json", Body = answer.ToJsonString() });
        });

        await ChooseAsync(page, "Suggest again");

        await Expect(Messages(page)).ToHaveTextAsync("The new suggestion is there.");
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S4_What_becomes_of_a_video_is_said_politely_and_the_focus_stays(string engine)
    {
        using var captions = new ManualResetEventSlim(false);
        App.Captions.For("ccccccccccc", () =>
        {
            captions.Wait(TimeSpan.FromSeconds(30), CancellationToken.None);
            return Captions("The new one");
        });
        using var failure = new ManualResetEventSlim(false);
        App.Captions.For("ddddddddddd", () =>
        {
            failure.Wait(TimeSpan.FromSeconds(30), CancellationToken.None);
            return CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language.");
        });
        App.Llm.Returns(GistOutput());
        var (first, _) = await SeedTwoAsync();
        var page = await OpenAsync(engine, Screens.Laptop, "/items/" + first);
        await SuggestionButton(page).FocusAsync();

        var added = await Api.SubmitLinkAsync("https://youtu.be/ccccccccccc", Ct).ItemIdAsync();
        await Expect(Rows(page)).ToHaveCountAsync(3);
        captions.Set();
        await Expect(Messages(page)).ToHaveTextAsync("The new one: Done");
        await Expect(SuggestionButton(page)).ToBeFocusedAsync();
        await Api.SubmitLinkAsync("https://youtu.be/ddddddddddd", Ct);
        await Expect(Rows(page)).ToHaveCountAsync(4); // only what the page knew before can become something else
        failure.Set();
        await Expect(Messages(page)).ToHaveTextAsync(new Regex(": Couldn't make a gist$"));

        // The open one says its steps itself, once.
        App.Llm.ReturnsVerdict("skip", "The new reason.");
        await Dots(page).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Choice(page, "Suggest again")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Messages(page)).ToHaveTextAsync(new Regex("The new suggestion is there\\.$")); // with its beginning, when it is that quick
        await Expect(Dots(page)).ToBeFocusedAsync();

        // What the owner did and what went wrong is said at once.
        Expected.Add("ailed");
        Expected.Add("/api/v1/");
        await page.RouteAsync($"**/api/v1/items/{first}/**", route => route.AbortAsync());
        await OpenSuggestionAsync(page);
        await Button(Gist(page), "Skim").ClickAsync();
        await Expect(Gist(page).GetByRole(AriaRole.Alert)).ToContainTextAsync("Not saved");
        await page.UnrouteAllAsync();
        await Api.DeleteGistAsync(added, Ct);
    }

    /// <summary>Spec 007, FR-020 and FR-026: what the video goes on to by itself is there to be found, and never speaks over the video.</summary>
    [Theory]
    [EveryEngine]
    public async Task What_plays_can_be_found_and_is_not_read_out_when_it_goes_on(string engine)
    {
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "Rye at home", additions: [], verdict: "skim", marks: ["K1", "K3"], cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Laptop, "/items/" + id);
        await page.GetByRole(AriaRole.Button, new() { Name = "Play the 2 marked points · 7 min" }).ClickAsync();
        var chosen = page.GetByRole(AriaRole.Group, new() { Name = "What plays" }).Locator("[aria-pressed=true]");
        await Expect(chosen).ToHaveAccessibleNameAsync("Marked point 1 of 2");
        await Expect(page.Locator(".transcript li[aria-current=true]")).ToContainTextAsync("seeded sentence number 0"); // moved before it plays, it would stay paused
        await SuggestionButton(page).FocusAsync();
        await page.EvaluateAsync(
            """
            () => {
              window.said = []
              new MutationObserver((changes) => {
                for (const { target } of changes) {
                  const place = (target.parentElement ?? target).closest('[role=status], [role=alert], [aria-live]')
                  if (place && place.textContent.trim() !== '') said.push(place.textContent.trim())
                }
              }).observe(document.body, { subtree: true, childList: true, characterData: true })
            }
            """);

        await StandIn.DoAsync(page, "move(199.3)"); // over the end of the first one

        await Expect(chosen).ToHaveAccessibleNameAsync("Marked point 2 of 2");
        await Expect(page.Locator(".transcript li[aria-current=true]")).ToContainTextAsync("seeded sentence number 40");
        await StandIn.DoAsync(page, "move(409.5)");
        await Expect(page.Locator(".transcript li[aria-current=true]")).ToContainTextAsync("seeded sentence number 41");
        await Expect(page.Locator(".transcript li[aria-current=true]")).ToHaveCountAsync(1);
        await Expect(SuggestionButton(page)).ToBeFocusedAsync();
        Assert.Empty(await page.EvaluateAsync<string[]>("said"));
        await Expect(page.Locator(".transcript[aria-live], .transcript [aria-live], .timeline [aria-live]")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task A_line_of_the_transcript_that_was_asked_for_has_the_focus(string engine)
    {
        var (first, _) = await SeedTwoAsync();
        var page = await OpenAsync(engine, Screens.Laptop, "/items/" + first);

        await Gist(page).GetByRole(AriaRole.Link, new() { Name = "In transcript at 3:20" }).ClickAsync();

        var line = await CurrentLineAsync(page);
        await Expect(line).ToBeFocusedAsync();
        await Expect(line).ToContainTextAsync("seeded sentence number 20");
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S5_Nothing_is_told_by_colour_alone(string engine)
    {
        StartApp();
        await App.SeedGistAsync("bbbbbbbbbbb", "Another", verdict: "skip", closeCall: true, cancellationToken: Ct);
        var id = await App.SeedGistAsync(
            "aaaaaaaaaaa", "A gist", additions: [new(100, "A demonstration", AdditionKind.Substance), new(300, "A word from the sponsor", AdditionKind.Filler)], verdict: "skim", marks: ["K2"], cancellationToken: Ct);
        await Api.RateAsync(id, "watch", Ct);
        var page = await OpenAsync(engine, Screens.Laptop, "/items/" + id + "#t100");

        await Expect(Gist(page).Locator(".suggestion-line")).ToHaveTextAsync(new Regex("^\\s*You: Watch, Skim was suggested\\s*$"));
        await Expect(Rows(page).Last).ToContainTextAsync("Close call");
        await Expect(Gist(page).Locator(".moment").Filter(new() { HasText = "Second point" })).ToContainTextAsync("worth jumping to");
        await OpenAboutAsync(page);
        await Expect(Gist(page).Locator(".moment").Filter(new() { HasText = "sponsor" })).ToContainTextAsync("filler", new() { IgnoreCase = true });
        await OpenSuggestionAsync(page);
        await Expect(Button(Gist(page), "Watch")).ToHaveAttributeAsync("aria-pressed", "true");

        // The open gist and the line that was asked for have a bar beside them, also where a system has colours of its own.
        await Expect(await CurrentLineAsync(page)).ToBeVisibleAsync();
        Assert.Equal("4px 0px", await page.EvaluateAsync<string>("[...document.querySelectorAll('.list-column .row')].map(r => getComputedStyle(r).borderLeftWidth).join(' ')"));
        Assert.Equal("4px solid", await page.Locator(".transcript li[aria-current]").EvaluateAsync<string>("e => { const bar = getComputedStyle(e, '::before'); return `${bar.borderLeftWidth} ${bar.borderLeftStyle}` }"));

        // In the colour of the text: yellow means "now", and this line may be another one than the one that is playing (006 research R8).
        Assert.True(await page.Locator(".transcript li[aria-current]").EvaluateAsync<bool>(
            "e => getComputedStyle(e, '::before').borderLeftColor === getComputedStyle(e).color && getComputedStyle(e).backgroundColor === getComputedStyle(e.previousElementSibling).backgroundColor"));
        if (engine == Browsers.Chromium)
        {
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            Assert.NotEqual(
                await Button(Gist(page), "Watch").EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"),
                await Button(Gist(page), "Skim").EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
        }
    }

    /// <summary>Spec 009: everything in the search has a name and says whether it is on, and what was found is said.</summary>
    [Theory]
    [EveryEngine]
    public async Task The_search_says_what_it_is_what_is_on_and_what_was_found(string engine)
    {
        StartApp();
        await App.StoreAsync(
            [new("Glaicer maps", Tags: ["ice"]), new("Glacier lakes", Verdict: "watch", Tags: ["ice", "water"]), new("Glacier walks", Verdict: "skim", Tags: ["ice"]), new("Tides")],
            cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Laptop);
        await Expect(Rows(page)).ToHaveCountAsync(4);
        var search = page.GetByRole(AriaRole.Search, new() { Name = "Search your gists", Exact = true });
        var field = search.GetByRole(AriaRole.Textbox, new() { Name = "Search your gists", Exact = true });
        var verdicts = search.GetByRole(AriaRole.Group, new() { Name = "Verdict", Exact = true });
        var chosen = search.GetByRole(AriaRole.List, new() { Name = "Chosen filters" });

        var filters = Button(search, "Filters");
        await Expect(filters).ToHaveAttributeAsync("aria-expanded", "false");
        await filters.ClickAsync();
        await Expect(filters).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(verdicts.GetByRole(AriaRole.Button, new() { Pressed = false })).ToHaveTextAsync(["Watch", "Skim", "Skip"]);
        await Button(verdicts, "Skim").ClickAsync();
        await Expect(verdicts.GetByRole(AriaRole.Button, new() { Pressed = true })).ToHaveTextAsync(["Skim"]);
        await Expect(Messages(page)).ToHaveTextAsync("1 gist");
        await Button(verdicts, "Skim").ClickAsync();

        var opened = page.Locator($"[id='{await filters.GetAttributeAsync("aria-controls")}']").GetByRole(AriaRole.Group, new() { Name = "Tags", Exact = true });
        var ice = new Regex("^ice ?, 3 gists$");
        await opened.GetByRole(AriaRole.Button, new() { NameRegex = ice }).ClickAsync();
        await Expect(opened.GetByRole(AriaRole.Button, new() { Pressed = true })).ToHaveAccessibleNameAsync(ice);
        await Expect(chosen.GetByRole(AriaRole.Button)).ToHaveAccessibleNameAsync("Remove the tag ice");
        await Expect(Messages(page)).ToHaveTextAsync("3 gists");

        await field.FillAsync("glacier");
        await Expect(Messages(page)).ToHaveTextAsync("2 gists");
        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Your videos" }).GetByRole(AriaRole.Listitem)).ToHaveCountAsync(2);
        await Button(page, "Show 1 with a similar spelling").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Similar spelling", Level = 2 })).ToBeFocusedAsync(); // which says it
        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Videos with a similar spelling" }).GetByRole(AriaRole.Listitem)).ToHaveCountAsync(1);

        await field.FillAsync("galcier");
        await Expect(Messages(page)).ToHaveTextAsync("2 gists with a similar spelling");
        await field.FillAsync("zeppelin");
        await Expect(Messages(page)).ToHaveTextAsync("No gist fits this search.");
        await Expect(field).ToBeFocusedAsync();

        if (engine == Browsers.Chromium)
        {
            // Also where a system has colours of its own, what is on looks different.
            await Button(verdicts, "Watch").ClickAsync();
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            const string Colour = "e => getComputedStyle(e).backgroundColor";
            Assert.NotEqual(await Button(verdicts, "Watch").Locator(".face").EvaluateAsync<string>(Colour), await Button(verdicts, "Skim").Locator(".face").EvaluateAsync<string>(Colour));
            await field.FillAsync("");
            await Expect(opened.GetByRole(AriaRole.Button)).ToHaveCountAsync(2);
            Assert.NotEqual(await opened.Locator("[data-tag=ice] .tag-label").EvaluateAsync<string>(Colour), await opened.Locator("[data-tag=water] .tag-label").EvaluateAsync<string>(Colour));
        }
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S6_Zoomed_to_400_percent_a_laptop_gets_the_phone_layout_and_everything_can_be_read(string engine)
    {
        var (first, _) = await SeedTwoAsync();
        await Api.RateAsync(first, "skip", Ct);
        var page = await OpenAsync(engine, Screens.Window(320, "phone", height: 225));
        foreach (var path in new[] { "/", "/items/" + first, "/settings", "/settings/system", "/settings/ratings", "/settings/integrations", $"/taste/ratings/{(await Api.GetItemAsync(first, Ct)).Gist!.Rating!.Id}", "/taste/check" })
        {
            await page.GotoAsync(path);
            await Expect(Title(page)).ToBeAttachedAsync();
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-layout", "phone");
            await AssertNoSidewaysScrollingAsync(page);
            var cut = await page.EvaluateAsync<string[]>(
                "[...document.querySelectorAll('#content *, .bar *')].filter(e => getComputedStyle(e).overflowX === 'hidden' && !e.closest('.visually-hidden') && e.scrollWidth > e.clientWidth + 1).map(e => e.outerHTML.slice(0, 160))");
            Assert.Empty(cut);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task US6_S7_With_less_motion_nothing_slides_or_spins(string engine)
    {
        var (first, _) = await SeedTwoAsync();
        var page = await OpenAsync(engine, Screens.Named(Screens.Laptop), "/items/" + first, motion: ReducedMotion.Reduce);
        await OpenAboutAsync(page);
        await ChooseAsync(page, "Delete");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();

        Assert.Equal(0, await page.EvaluateAsync<int>("document.getAnimations().length"));
        var moving = await page.EvaluateAsync<string[]>(
            """
            [...document.querySelectorAll('*')].filter((e) => {
              const s = getComputedStyle(e)
              return s.animationName !== 'none' || s.transitionDuration.split(',').some((d) => parseFloat(d) > 0) || s.scrollBehavior === 'smooth'
            }).map((e) => e.outerHTML.slice(0, 100))
            """);
        Assert.Empty(moving);
    }
}
