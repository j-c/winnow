using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US6 with the keyboard alone: no test here touches or clicks anything.</summary>
public sealed class US6_KeyboardTests : InterfaceTest
{
    public US6_KeyboardTests() => Player = new StandIn();

    private static ILocator Dialog(IPage page) => page.GetByRole(AriaRole.Dialog);

    private static Task<bool> HasFocusAsync(ILocator control) => control.EvaluateAsync<bool>("e => e === document.activeElement");

    /// <summary>
    /// What has the focus must be on the screen, with a ring around it that is hidden neither by the bar nor by a docked player. WebKit moves
    /// the focus first and brings it into sight a moment later. In the player it is the player that shows it.
    /// </summary>
    private static async Task AssertFocusIsSeenAsync(IPage page)
    {
        string? fault = null;
        for (var i = 0; i < 40; i++)
        {
            fault = await FaultOfFocusAsync(page);
            if (fault is null)
            {
                return;
            }

            await Task.Delay(25, Ct);
        }

        Assert.Fail(fault!);
    }

    private static Task<string?> FaultOfFocusAsync(IPage page) => page.EvaluateAsync<string?>(
            """
            () => {
              const e = document.activeElement
              if (e === document.body || e.matches('iframe')) return null
              const faces = e.closest('.search') ? [e.querySelector('.face'), e.parentElement.querySelector(':scope > .face')] : [] // what one sees of it
              const ring = [getComputedStyle(e), getComputedStyle(e, '::after'), ...faces.filter(Boolean).map((face) => getComputedStyle(face))].some((s) => s.outlineStyle !== 'none' && parseFloat(s.outlineWidth) >= 2)
              const { top, bottom, left, right } = e.getBoundingClientRect()
              const isDocked = document.documentElement.dataset.player === 'docked' && !e.closest('.video-column')
              const covers = e.closest('.bar, dialog, .skip-link') ? [] : [document.querySelector('.bar'), isDocked ? document.querySelector('.video-column') : null]
              const edge = Math.max(0, ...covers.map((c) => c?.getBoundingClientRect().bottom ?? 0))
              const seen = bottom > edge && top < innerHeight && right > 0 && left < innerWidth
              return ring && seen ? null : `${ring ? 'not on the screen' : 'without a ring'}: ${e.outerHTML.slice(0, 160)}`
            }
            """);

    /// <summary>Goes back to the dots, which stand above the verdict, and in the menu with the arrow.</summary>
    private static async Task ChooseWithKeysAsync(IPage page, string name)
    {
        if (!await HasFocusAsync(Dots(page)))
        {
            await TabToAsync(page, Dots(page), "Shift+Tab");
        }

        await page.Keyboard.PressAsync("Enter");
        for (var i = 0; i < 3 && !await HasFocusAsync(Choice(page, name)); i++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
            await AssertFocusIsSeenAsync(page);
        }

        await Expect(Choice(page, name)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
    }

    /// <summary>Presses Tab, or the key for the other direction, until the control has the focus.</summary>
    private static async Task TabToAsync(IPage page, ILocator control, string key = "Tab")
    {
        await Expect(control).ToBeVisibleAsync();
        for (var i = 0; i < 60; i++)
        {
            await page.Keyboard.PressAsync(key);
            await AssertFocusIsSeenAsync(page);
            if (await HasFocusAsync(control))
            {
                return;
            }
        }

        Assert.Fail("Tab never came to " + control);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US6_A_video_is_submitted_opened_rated_and_deleted_with_the_keyboard_alone(string engine, string screen)
    {
        App.Captions.For("aaaaaaaaaaa", Captions("The new one"));
        App.Llm.Returns(GistOutput("What it is about."));
        StartApp();
        await App.SeedDoneItemsAsync(3, cancellationToken: Ct);
        var page = await OpenAsync(engine, screen);
        await Expect(Rows(page)).ToHaveCountAsync(3);

        await TabToAsync(page, page.GetByLabel("Paste a YouTube link"));
        await page.Keyboard.TypeAsync("https://youtu.be/aaaaaaaaaaa");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Rows(page).First).ToContainTextAsync("Suggestion: Watch");
        await Expect(page.GetByLabel("Paste a YouTube link")).ToBeFocusedAsync(); // for the next link
        await Expect(page.GetByLabel("Paste a YouTube link")).ToHaveValueAsync("");

        await TabToAsync(page, Rows(page).First.GetByRole(AriaRole.Link));
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveTitleAsync("W · The new one");
        await Expect(Gist(page)).ToContainTextAsync("What it is about.");

        await TabToAsync(page, SuggestionButton(page));
        await page.Keyboard.PressAsync("Enter");
        await Expect(SuggestionButton(page)).ToBeFocusedAsync();
        await TabToAsync(page, Button(Gist(page), "Watch"));
        await page.Keyboard.PressAsync("Space");
        await Expect(Gist(page)).ToContainTextAsync("You: Watch");
        await Expect(Button(Gist(page), "Watch")).ToBeFocusedAsync();
        await TabToAsync(page, Button(Gist(page), "Needed the detail"));
        await page.Keyboard.PressAsync("Enter");
        await Expect(Button(Gist(page), "Needed the detail")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Gist(page).GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();
        var rating = (await Api.GetItemAsync((await Api.GetLibraryAsync(Ct))[0].Id, Ct)).Gist!.Rating!;
        Assert.Equal("watch", rating.Verdict);
        Assert.Equal(["needed_the_detail"], rating.Reasons);

        App.Llm.Returns(GistOutput("What it says the second time.")).ReturnsTags("clocks");
        await ChooseWithKeysAsync(page, "Reprocess");
        await Expect(Gist(page)).ToContainTextAsync("What it says the second time.");
        await Expect(Gist(page).GetByRole(AriaRole.List, new() { Name = "Tags" })).ToHaveTextAsync("clocks");
        await Expect(Dots(page)).ToBeFocusedAsync();
        await Expect(Gist(page)).ToContainTextAsync("You: Watch");

        await ChooseWithKeysAsync(page, "Delete");
        await Expect(Button(Dialog(page), "Cancel")).ToBeFocusedAsync();
        await TabToAsync(page, Button(Dialog(page), "Delete"));
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(Rows(page)).ToHaveCountAsync(3);
        await Expect(page.Locator("#content h1")).ToBeFocusedAsync();
    }

    /// <summary>Spec 008, FR-027: a link that somebody sent is added, and everything under "Adding videos" is used.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Videos_from_elsewhere_are_added_and_set_up_with_the_keyboard_alone(string engine, string screen)
    {
        App.Captions.For("aaaaaaaaaaa", Captions("The new one"));
        App.Llm.Returns(GistOutput());
        StartApp();
        var options = Screens.Named(screen).Options(engine);
        if (screen == Screens.Phone)
        {
            options.UserAgent = Screens.Android;
        }

        var page = await OpenAsync(await NewContextAsync(engine, options), "/?ask=https%3A%2F%2Fyoutu.be%2Faaaaaaaaaaa");
        await TabToAsync(page, Button(page, "Get gist"));
        await page.Keyboard.PressAsync("Enter");
        await Expect(Rows(page).First).ToContainTextAsync("The new one");

        await page.GotoAsync("/settings/integrations");
        await Expect(page.Locator(".adding")).ToBeVisibleAsync();
        await OfferInstallingAsync(page);
        await TabToAsync(page, Button(page, "Download the button"));
        await AssertFocusIsSeenAsync(page);
        await page.RunAndWaitForDownloadAsync(() => page.Keyboard.PressAsync("Enter"));
        await Expect(Button(page, "Download the button")).ToBeFocusedAsync();
        if (screen != Screens.Phone)
        {
            return; // nothing to install on a computer
        }

        await TabToAsync(page, Button(page, "Install Winnow"));
        await AssertFocusIsSeenAsync(page);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByText("Your browser installs Winnow now.")).ToBeFocusedAsync();
    }

    /// <summary>Spec 009, ui.md "Keyboard and screen readers": through everything in the search in its order, changed, and emptied again.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task The_library_is_searched_with_the_keyboard_alone(string engine, string screen)
    {
        StartApp();
        await App.StoreAsync(
            [new("Glaicer maps", Tags: ["ice"]), new("Glacier lakes", Verdict: "watch", Tags: ["ice", "water"]), new("Glacier walks", Verdict: "watch", Tags: ["ice"]), new("Tides", Tags: ["water"])],
            cancellationToken: Ct);
        var page = await OpenAsync(engine, screen);
        await Expect(Rows(page)).ToHaveCountAsync(4);
        var search = page.GetByRole(AriaRole.Search, new() { Name = "Search your gists" });
        var field = search.GetByRole(AriaRole.Textbox, new() { Name = "Search your gists" });
        ILocator Named(string name) => Button(search, name);
        async Task NextAsync(ILocator control, string key = "Tab")
        {
            await page.Keyboard.PressAsync(key);
            await Expect(control).ToBeFocusedAsync();
            await AssertFocusIsSeenAsync(page);
        }

        await TabToAsync(page, field);
        await page.Keyboard.TypeAsync("glacier");
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await NextAsync(Named("Empty the field"));
        await NextAsync(Named("Filters"));
        await page.Keyboard.PressAsync("Enter");
        await Expect(Named("Filters")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(search.GetByRole(AriaRole.Textbox, new() { Name = "Find a tag" })).ToBeVisibleAsync(); // comes with the first answer about tags
        await NextAsync(Named("Watch"));
        await page.Keyboard.PressAsync("Space");
        await Expect(Named("Watch")).ToHaveAttributeAsync("aria-pressed", "true");
        await NextAsync(Named("Skim"));
        await NextAsync(Named("Skip"));
        await NextAsync(search.GetByRole(AriaRole.Textbox, new() { Name = "Find a tag" }));
        await page.Keyboard.TypeAsync("wat");
        await Expect(search.GetByRole(AriaRole.Group, new() { Name = "Tags" }).GetByRole(AriaRole.Button)).ToHaveCountAsync(1);
        var water = search.GetByRole(AriaRole.Button, new() { NameRegex = new("^water ?, 1 gist$") });
        await NextAsync(water);
        await page.Keyboard.PressAsync("Space");
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(water).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(Named("Filters")).ToBeFocusedAsync();
        await Expect(Named("Filters")).ToHaveAttributeAsync("aria-expanded", "false");
        await AssertFocusIsSeenAsync(page);
        await NextAsync(Named("Remove the verdict Watch"));
        await NextAsync(Named("Remove the tag water"));
        await NextAsync(Named("Clear"));
        await NextAsync(Rows(page).First.GetByRole(AriaRole.Link));

        // Back to what is set, which goes away one after the other
        await NextAsync(Named("Clear"), "Shift+Tab");
        await NextAsync(Named("Remove the tag water"), "Shift+Tab");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(Named("Clear")).ToBeFocusedAsync();
        await NextAsync(Named("Remove the verdict Watch"), "Shift+Tab");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Named("Remove the verdict Watch")).ToHaveCountAsync(0);

        // To the similar ones, and on from there
        await TabToAsync(page, Button(page, "Show 1 with a similar spelling"));
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Similar spelling" })).ToBeFocusedAsync();
        await NextAsync(page.GetByRole(AriaRole.Link, new() { Name = "Glaicer maps" }));

        await TabToAsync(page, field, "Shift+Tab");
        await page.Keyboard.PressAsync("Escape");
        await Expect(field).ToHaveValueAsync(string.Empty);
        await Expect(field).ToBeFocusedAsync();
        await Expect(Rows(page)).ToHaveCountAsync(4);
        await page.Keyboard.PressAsync("Escape");
        await Expect(field).ToBeFocusedAsync();
    }

    /// <summary>Spec 006, FR-034: played from a time and from the beginning, into the player and out of it, back to what plays, and closed.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task A_video_is_played_with_the_keyboard_alone(string engine, string screen)
    {
        StartApp();
        var id = await App.SeedGistAsync(
            "aaaaaaaaaaa", "Rye at home", additions: [.. Enumerable.Range(1, 12).Select(n => new Addition(400 + (n * 10), $"Something to see, number {n}", AdditionKind.Substance))],
            verdict: "skim", marks: [.. Enumerable.Range(1, 12).Select(n => $"A{n}")], cancellationToken: Ct);
        var page = await OpenAsync(engine, screen, "/items/" + id);
        await page.SetViewportSizeAsync(page.ViewportSize!.Width, 740);
        var (time, current) = (Gist(page).GetByRole(AriaRole.Link, new() { Name = "Play from 3:20" }).First, Gist(page).Locator(".moment[aria-current] .time"));
        var (frame, close) = (page.Locator("iframe"), Button(page, "Close player"));

        await TabToAsync(page, time);
        await page.Keyboard.PressAsync("Enter");
        await Expect(current).ToHaveAttributeAsync("aria-label", "Play from 3:20");
        await Expect(time).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);

        // Through the rest of the gist, into the player, out of it, and to its row: the order of the document
        await TabToAsync(page, Button(About(page), "About this gist"));
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Back to now · 3:20" })).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);
        await TabToAsync(page, frame);
        await TabToAsync(page, page.GetByRole(AriaRole.Link, new() { Name = "Watch on YouTube" }));
        await page.Keyboard.PressAsync("Tab");
        await Expect(close).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);

        // Back to what plays
        for (var i = 0; i < 20 && !await page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Back to now") }).EvaluateAsync<bool>("e => e === document.activeElement"); i++)
        {
            await page.Keyboard.PressAsync("Shift+Tab");
        }

        await page.Keyboard.PressAsync("Enter");
        await Expect(current).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);

        await TabToAsync(page, close);
        await page.Keyboard.PressAsync("Enter");
        await Expect(Button(page, "Play video")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(frame).ToBeFocusedAsync();
        await Expect(current).ToHaveAttributeAsync("aria-label", "Play from 0:00");
    }

    /// <summary>Spec 007, FR-026: the marked points begun, skipped and left, and back in the transcript, in the order of ui.md.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task The_marked_points_are_played_with_the_keyboard_alone(string engine, string screen)
    {
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "Rye at home", additions: [], verdict: "skim", marks: ["K1", "K2"], captionLines: 120, cancellationToken: Ct);
        var page = await OpenAsync(engine, screen, "/items/" + id);
        await page.SetViewportSizeAsync(page.ViewportSize!.Width, 740);
        var choice = page.GetByRole(AriaRole.Group, new() { Name = "What plays" });
        var (whole, marked) = (choice.GetByRole(AriaRole.Button).First, choice.GetByRole(AriaRole.Button).Last);
        var (previous, next, frame) = (Button(page, "Previous marked point"), Button(page, "Next marked point"), page.Locator("iframe"));
        var link = page.GetByRole(AriaRole.Link, new() { Name = "Watch on YouTube" });

        await TabToAsync(page, Button(page, "Play video"));
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Play the 2 marked points") })).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);
        await page.Keyboard.PressAsync("Enter");
        await Expect(frame).ToBeFocusedAsync();
        await Expect(marked).ToHaveAccessibleNameAsync("Marked point 1 of 2");

        // From the player on, in the order in which they stand there
        await TabToAsync(page, previous);
        foreach (var control in new[] { next, whole, marked, link, Button(page, "Close player") })
        {
            await AssertFocusIsSeenAsync(page);
            await page.Keyboard.PressAsync("Tab");
            await Expect(control).ToBeFocusedAsync();
        }

        await TabToAsync(page, next, "Shift+Tab");
        await page.Keyboard.PressAsync("Enter");
        await Expect(marked).ToHaveAccessibleNameAsync("Marked point 2 of 2");
        await Expect(next).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Space");
        await Expect(whole).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(whole).ToBeFocusedAsync();
        await Expect(next).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Tab");
        await Expect(marked).ToHaveAccessibleNameAsync("Marked points");
        await page.Keyboard.PressAsync("Enter");
        await Expect(marked).ToHaveAccessibleNameAsync("Marked point 2 of 2");
        await Expect(marked).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);

        if (screen == Screens.Phone)
        {
            return; // where the two ways back are one, and that is tried above
        }

        await page.Locator(".transcript-column").EvaluateAsync("e => { e.scrollTop = e.scrollHeight }");
        var back = page.Locator(".transcript-column").GetByRole(AriaRole.Button, new() { NameRegex = new("^Back to now") });
        await Expect(back).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Shift+Tab"); // so that the ring is that of the keyboard
        await back.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".transcript li[aria-current=true] a")).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US6_S1_Tab_comes_to_every_control_in_the_order_of_reading(string engine, string screen)
    {
        StartApp();
        await App.SeedDoneItemsAsync(3, cancellationToken: Ct);
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "A gist", additions: [], captionLines: 5, cancellationToken: Ct);
        await Api.RateAsync(id, "skip", Ct);
        var page = await OpenAsync(engine, screen);
        foreach (var path in new[] { "/", "/items/" + id, "/settings", "/settings/integrations", "/settings/ratings", $"/taste/ratings/{(await Api.GetItemAsync(id, Ct)).Gist!.Rating!.Id}", "/taste/check" })
        {
            await page.GotoAsync(path);
            await Expect(page.Locator("#content h1")).ToBeAttachedAsync();
            await Expect(page.Locator(".loading")).ToHaveCountAsync(0); // its word comes only when it takes a moment
            await Expect(page.Locator(".transcript li")).ToHaveCountAsync(path.Contains("/items/", StringComparison.Ordinal) && screen != Screens.Phone ? 5 : 0);
            if (path.Contains("/items/", StringComparison.Ordinal))
            {
                await OpenSuggestionAsync(page);
            }

            var controls = await page.EvaluateAsync<int>(
                """
                () => {
                  window.controls = [...document.querySelectorAll('a[href], button, input, textarea')].filter((e) => e.getClientRects().length > 0 && e.tabIndex >= 0)
                  return window.controls.length
                }
                """);
            Assert.True(controls > 4, $"{path} has only {controls} controls.");
            if (path.Contains("/items/", StringComparison.Ordinal))
            {
                await page.EvaluateAsync("window.controls[0].focus()"); // opening the parts has moved the focus
            }

            // The order in the document is the order of reading, and no control has an order of its own.
            for (var n = path.Contains("/items/", StringComparison.Ordinal) ? 1 : 0; n < controls; n++)
            {
                await page.Keyboard.PressAsync("Tab");
                await AssertFocusIsSeenAsync(page);
                var at = await page.EvaluateAsync<int>("window.controls.indexOf(document.activeElement)");
                Assert.True(at == n, $"{path}: control {n} is {await page.EvaluateAsync<string>("n => window.controls[n].outerHTML.slice(0, 160)", n)}, and the focus is on {await page.EvaluateAsync<string>("document.activeElement.outerHTML.slice(0, 160)")}");
            }
        }

        // Link past the list, bar, list, gist, the video's place, transcript (ui.md, "Frame")
        await page.GotoAsync("/items/" + id);
        await Expect(SuggestionButton(page)).ToBeVisibleAsync();
        var parts = await page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('.skip-link, .bar, .list-column, .gist-column, .video-column, .transcript-column')]
              .filter((e) => e.getClientRects().length > 0).map((e) => e.classList[0])
            """);
        Assert.Equal(screen == Screens.Phone
            ? ["skip-link", "bar", "gist-column"]
            : ["skip-link", "bar", "list-column", "gist-column", "video-column", "transcript-column"], parts);
    }

    [Theory]
    [EveryEngine("/", Screens.Phone)]
    [EveryEngine("/", Screens.Laptop)]
    [EveryEngine("a gist", Screens.Laptop)]
    [EveryEngine("/settings/system", Screens.Laptop)]
    public async Task US6_S1_The_first_link_leads_past_the_list(string engine, string place, string screen)
    {
        StartApp();
        await App.SeedDoneItemsAsync(20, cancellationToken: Ct);
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "A gist", additions: [], cancellationToken: Ct);
        var page = await OpenAsync(engine, screen, place == "a gist" ? "/items/" + id : place);
        await Expect(page.Locator("#content h1")).ToBeAttachedAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Skip to the content" })).ToBeFocusedAsync();
        await AssertFocusIsSeenAsync(page);
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("#content")).ToBeFocusedAsync();
        if (await page.Locator("#content").Locator("a, button, input, textarea").CountAsync() > 0)
        {
            await page.Keyboard.PressAsync("Tab");
            Assert.True(await page.EvaluateAsync<bool>("document.activeElement.parentElement.closest('#content') !== null"), "Tab did not go on from there.");
        }

        await Expect(page).ToHaveURLAsync(Address + (place == "a gist" ? "/items/" + id : place));
    }

    [Theory]
    [EveryEngine("delete in the list", Screens.Laptop)]
    [EveryEngine("delete a gist", Screens.Laptop)]
    [EveryEngine("delete a gist", Screens.Phone)]
    [EveryEngine("strip", Screens.Tablet)]
    [EveryEngine("leave", Screens.Laptop)]
    [EveryEngine("default", Screens.Laptop)]
    [EveryEngine("forget", Screens.Laptop)]
    [EveryEngine("remove", Screens.Laptop)]
    public async Task US6_S3_A_question_keeps_the_focus_and_Escape_changes_nothing_and_gives_it_back(string engine, string question, string screen)
    {
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "A gist", additions: [], cancellationToken: Ct);
        await Api.RateAsync(id, "skip", Ct);
        await Api.DescribeAsync("Only proofs.", Ct);
        var (path, name) = question switch
        {
            "delete in the list" => ("/", "Delete “A gist”"),
            "delete a gist" => ("/items/" + id, "More actions"),
            "strip" => ("/items/" + id, "Show the list"),
            "leave" => ("/settings/system", ""),
            "default" => ("/settings/system", "Back to the default…"),
            "forget" => ("/settings/ratings", "Forget all ratings…"),
            _ => ($"/taste/ratings/{(await Api.GetItemAsync(id, Ct)).Gist!.Rating!.Id}", "Remove this rating"),
        };
        var page = await OpenAsync(engine, screen, path);
        await Expect(page.Locator("#content h1")).ToBeAttachedAsync();
        ILocator opener;
        if (question == "leave")
        {
            await Description(page).FillAsync("Half a thought");
            opener = page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Winnow" });
            await opener.FocusAsync();
        }
        else
        {
            opener = Button(page, name);
            await TabToAsync(page, opener);
        }

        await page.Keyboard.PressAsync("Enter");
        if (question == "delete a gist")
        {
            await page.Keyboard.PressAsync("End");
            await Expect(Choice(page, "Delete")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");
        }

        await Expect(Dialog(page)).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("document.querySelector('dialog').contains(document.activeElement)"), "The focus is not in the dialog.");
        await Expect(Dialog(page)).ToHaveAccessibleNameAsync(new Regex(".+"));

        for (var i = 0; i < 8; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            Assert.True(await page.EvaluateAsync<bool>("document.activeElement === document.body || document.querySelector('dialog').contains(document.activeElement)"), "The focus left the dialog.");
        }

        await page.Keyboard.PressAsync("Escape");
        await Expect(Dialog(page)).ToHaveCountAsync(0);
        await Expect(opener).ToBeFocusedAsync();
        await Expect(page).ToHaveURLAsync(Address + path);
        Assert.Equal("skip", (await Api.GetItemAsync(id, Ct)).OwnersVerdict);
        Assert.Equal("Only proofs.", (await Api.GetDescriptionAsync(Ct)).Text);
        if (question == "leave")
        {
            await Expect(Description(page)).ToHaveValueAsync("Half a thought");
        }
    }

    [Theory]
    [EveryEngine]
    public async Task After_deleting_in_the_list_the_focus_is_on_the_next_gist(string engine)
    {
        StartApp();
        await App.SeedDoneItemsAsync(3, cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Laptop);
        await TabToAsync(page, Button(page, "Delete “Seeded video 0000002”"));
        await page.Keyboard.PressAsync("Enter");
        await Expect(Dialog(page)).ToBeVisibleAsync();
        await TabToAsync(page, Button(Dialog(page), "Delete"));
        await page.Keyboard.PressAsync("Enter");

        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Seeded video 0000001" })).ToBeFocusedAsync();
    }
}
