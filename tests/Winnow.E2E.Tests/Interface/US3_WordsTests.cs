using System.Collections.Concurrent;
using Microsoft.Playwright;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>
/// US3: words that are typed are never lost, and never saved before Save (FR-024 to FR-025b, SC-004). The only ones are the description on the
/// settings.
/// </summary>
public sealed class US3_WordsTests : InterfaceTest
{
    private const string Typed = "The tables matter more than the talk";

    private string _id = string.Empty;

    private async Task<IPage> OpenSettingsAsync(string engine, string screen = Screens.Laptop)
    {
        StartApp();
        _id = await App.SeedGistAsync("aaaaaaaaaaa", "The rated one", additions: [], cancellationToken: Ct);
        await Api.RateAsync(_id, "skim", Ct);
        var page = await OpenAsync(engine, screen, "/settings/taste");
        await Expect(Description(page)).ToHaveValueAsync(TasteText.Default);
        return page;
    }

    private async Task<string> SavedAsync() => (await Api.GetDescriptionAsync(Ct)).Text;

    private static async Task TypeAsync(IPage page, string text = Typed)
    {
        await Description(page).FillAsync(string.Empty);
        await Description(page).PressSequentiallyAsync(text);
    }

    private static ILocator Field(IPage page) => page.Locator(".draft");

    private static Task IsSavedAsync(IPage page) => Expect(Field(page).GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();

    /// <summary>Another device saves a description, and the page reads what is there because the owner comes back to it.</summary>
    private async Task ChangeElsewhereAsync(IPage page)
    {
        await Api.DescribeAsync("From another device.", Ct);
        await TurnAsync(page, hidden: true);
        await TurnAsync(page, hidden: false);
    }

    /// <summary>With a description of the owner's own there is a way back to the default.</summary>
    private static Task ShowsTheChangeAsync(IPage page) => Expect(Button(page, "Back to the default…")).ToBeVisibleAsync();

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S1_An_update_leaves_words_focus_and_cursor_and_Save_saves_them(string engine, string screen)
    {
        var page = await OpenSettingsAsync(engine, screen);
        await TypeAsync(page);
        await Description(page).EvaluateAsync("e => e.setSelectionRange(4, 10)");

        await ChangeElsewhereAsync(page);
        await ShowsTheChangeAsync(page);

        await Expect(Description(page)).ToHaveValueAsync(Typed);
        await Expect(Description(page)).ToBeFocusedAsync();
        Assert.Equal("tables", await Description(page).EvaluateAsync<string>("e => e.value.slice(e.selectionStart, e.selectionEnd)"));
        await Expect(Field(page)).ToContainTextAsync("Not saved yet");
        Assert.Equal("From another device.", await SavedAsync());

        await Button(page, "Save").ClickAsync(); // nothing was typed after the update
        await IsSavedAsync(page);
        Assert.Equal(Typed, await SavedAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task SC004_An_update_just_after_the_last_letter_loses_none(string engine)
    {
        var page = await OpenSettingsAsync(engine);
        await TypeAsync(page, "The tables matte");

        await ChangeElsewhereAsync(page);
        await page.Keyboard.TypeAsync("r"); // while the answer is on its way
        await ShowsTheChangeAsync(page);

        await Expect(Description(page)).ToHaveValueAsync("The tables matter");
        await Button(page, "Save").ClickAsync();
        await IsSavedAsync(page);
        Assert.Equal("The tables matter", await SavedAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S2_Words_are_saved_only_with_Save_and_the_browser_does_not_keep_them(string engine)
    {
        ConcurrentQueue<string> sent = new();
        var page = await OpenSettingsAsync(engine);
        page.Request += (_, request) => sent.Enqueue($"{request.Method} {request.Url} {request.PostData}");
        await TypeAsync(page);
        await page.GetByRole(AriaRole.Heading, new() { Level = 1 }).ClickAsync(); // leaves the field
        await ChangeElsewhereAsync(page);
        await ShowsTheChangeAsync(page);

        await Expect(Description(page)).ToHaveValueAsync(Typed);
        await Expect(Field(page)).ToContainTextAsync("Not saved yet");
        Assert.NotEmpty(sent);
        Assert.DoesNotContain(sent, s => s.Contains("tables", StringComparison.Ordinal));

        // Only Vue Router writes there, about how far a page was scrolled.
        var kept = await page.EvaluateAsync<string[]>(
            "async () => [JSON.stringify([{ ...localStorage }, { ...sessionStorage }, history.state, document.cookie, location.href]), Object.keys(localStorage) + '', Object.keys(sessionStorage) + '', (await indexedDB.databases()).length + '']");
        Assert.DoesNotContain("tables", kept[0], StringComparison.Ordinal);
        Assert.Equal(string.Empty, kept[1]);
        Assert.Contains(kept[2], new[] { string.Empty, "vue-router:scroll" });
        Assert.Equal("0", kept[3]);

        await Button(page, "Save").ClickAsync();
        await IsSavedAsync(page);
        Assert.Equal(Typed, await SavedAsync());
    }

    public static TheoryData<string, string, string> WaysToLeave()
    {
        TheoryData<string, string, string> all = [];
        foreach (var engine in Browsers.Chosen)
        {
            foreach (var screen in new[] { Screens.Phone, Screens.Laptop })
            {
                all.Add(engine, screen, "the library");
                all.Add(engine, screen, "the ratings");
                all.Add(engine, screen, "another group");
                all.Add(engine, screen, "Back");
            }
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(WaysToLeave))]
    public async Task US3_S3_Leaving_asks_and_staying_changes_nothing(string engine, string screen, string way)
    {
        var page = await OpenSettingsAsync(engine, screen);
        if (way == "Back")
        {
            await page.GotoAsync("/");
            await OpenSettingsGroupAsync(page, "Your taste");
        }

        await MarkPageAsync(page);

        // Nothing is asked while nothing is unsaved: also not after words were typed and taken back.
        await Description(page).FillAsync(TasteText.Default + "x");
        await Description(page).PressAsync("Backspace");
        await LeaveAsync(page, way);
        await Expect(page).Not.ToHaveURLAsync(Address + "/settings/taste");
        await Expect(LeaveQuestion(page)).ToHaveCountAsync(0);
        await ReturnAsync(page, way);
        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");

        await TypeAsync(page);
        await LeaveAsync(page, way);
        await Expect(LeaveQuestion(page)).ToBeVisibleAsync();
        await Expect(Button(LeaveQuestion(page), "Stay")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(LeaveQuestion(page)).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");
        await Expect(Description(page)).ToHaveValueAsync(Typed);
        await Expect(Field(page)).ToContainTextAsync("Not saved yet");

        await LeaveAsync(page, way);
        await Button(LeaveQuestion(page), "Leave without saving").ClickAsync();
        await Expect(page).Not.ToHaveURLAsync(Address + "/settings/taste");
        await ReturnAsync(page, way);
        await Expect(Description(page)).ToHaveValueAsync(TasteText.Default);
        Assert.Equal(TasteText.Default, await SavedAsync());
        await AssertNotReloadedAsync(page);
    }

    private static Task LeaveAsync(IPage page, string way) => way switch
    {
        "the library" => page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { NameRegex = new("^(Winnow|Library)$") }).ClickAsync(),
        "the ratings" => page.GetByRole(AriaRole.Link, new() { Name = "See your ratings" }).ClickAsync(),
        // On a phone up to the list of groups, elsewhere to the next group in the list beside it (spec 010)
        "another group" => page.GetByRole(AriaRole.Link, new() { NameRegex = new("^(All settings|Adding videos)$") }).ClickAsync(),
        _ => page.EvaluateAsync("history.back()"), // Playwright's own way back waits for a page that does not come
    };

    private static Task ReturnAsync(IPage page, string way) => page.EvaluateAsync(way == "Back" ? "history.forward()" : "history.back()");

    [Theory]
    [EveryEngine]
    public async Task US3_S3_Pressing_Back_twice_still_stays_at_the_right_address(string engine)
    {
        var page = await OpenSettingsAsync(engine);
        await page.GotoAsync($"/items/{_id}");
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Winnow" }).ClickAsync();
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true }).ClickAsync();
        await TypeAsync(page);

        await page.EvaluateAsync("window.moves = 0; addEventListener('popstate', () => window.moves++)");
        await page.EvaluateAsync("history.back()");
        await Expect(LeaveQuestion(page)).ToBeVisibleAsync();
        await page.EvaluateAsync("history.back()");
        await UntilAsync(() => page.EvaluateAsync<bool>("window.moves >= 2"), "the browser went back once more");
        await Button(LeaveQuestion(page), "Stay").ClickAsync();

        await Expect(LeaveQuestion(page)).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");
        await Expect(Description(page)).ToHaveValueAsync(Typed);
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S3_Reloading_and_closing_bring_up_the_browsers_own_question(string engine)
    {
        List<string> asked = [];
        var page = await OpenSettingsAsync(engine);
        page.Dialog += async (_, dialog) =>
        {
            asked.Add(dialog.Type);
            await dialog.AcceptAsync();
        };
        await page.ReloadAsync();
        await Expect(Description(page)).ToHaveValueAsync(TasteText.Default);
        Assert.Empty(asked);

        await TypeAsync(page);
        await page.ReloadAsync();
        await Expect(Description(page)).ToHaveValueAsync(TasteText.Default);
        Assert.Equal(["beforeunload"], asked);

        await TypeAsync(page);
        await page.CloseAsync(new() { RunBeforeUnload = true });
        await UntilAsync(() => Task.FromResult(asked.Count == 2), "the browser asked before closing");
        Assert.Equal(TasteText.Default, await SavedAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S8_Words_that_were_not_saved_say_so_and_stay_and_can_be_saved_again(string engine)
    {
        Expected.AddRange(["Failed to load resource", "due to access control checks", "ERR_FAILED"]);
        var page = await OpenSettingsAsync(engine);
        await page.RouteAsync("**/api/v1/taste/**", route => route.Request.Method == "GET" ? route.ContinueAsync() : route.AbortAsync());

        await TypeAsync(page);
        await Button(page, "Save").ClickAsync();
        await Expect(Field(page)).ToContainTextAsync("Not saved");
        await Expect(Field(page)).ToContainTextAsync("Winnow cannot be reached.");
        await Expect(Description(page)).ToHaveValueAsync(Typed);
        Assert.Equal(TasteText.Default, await SavedAsync());

        await page.UnrouteAllAsync();
        await Button(page, "Save").ClickAsync();
        await IsSavedAsync(page);
        Assert.Equal(Typed, await SavedAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S8_A_tap_a_link_and_a_deletion_that_were_not_saved_say_so_and_can_be_tried_again(string engine)
    {
        Expected.AddRange(["Failed to load resource", "due to access control checks", "ERR_FAILED"]);
        var page = await OpenSettingsAsync(engine);
        await page.GotoAsync($"/items/{_id}");
        await page.RouteAsync("**/api/v1/items**", route => route.Request.Method == "GET" ? route.ContinueAsync() : route.AbortAsync());
        await page.RouteAsync("**/api/v1/items/**", route => route.Request.Method == "GET" ? route.ContinueAsync() : route.AbortAsync());

        // A tap: the button goes back to what is saved.
        await OpenSuggestionAsync(page);
        await Button(Gist(page), "Watch").ClickAsync();
        var alert = Gist(page).Locator(".suggestion").GetByRole(AriaRole.Alert).Filter(new() { HasText = "Try again" });
        await Expect(alert).ToContainTextAsync("Not saved. Winnow cannot be reached.");
        await Expect(Button(Gist(page), "Skim")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Rows(page).First).ToContainTextAsync("You: Skim");

        // A link and a deletion
        await AddAsync(page, "https://youtu.be/ccccccccccc");
        await Expect(page.Locator("header").GetByRole(AriaRole.Alert)).ToHaveTextAsync("Winnow cannot be reached.");
        await Expect(page.GetByLabel("Paste a YouTube link")).ToHaveValueAsync("https://youtu.be/ccccccccccc");
        await ChooseAsync(page, "Delete");
        await Button(page.GetByRole(AriaRole.Dialog), "Delete").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToContainTextAsync("Not deleted. Winnow cannot be reached.");
        await Button(page.GetByRole(AriaRole.Dialog), "Cancel").ClickAsync();
        Assert.Equal("skim", (await Api.GetItemAsync(_id, Ct)).OwnersVerdict);

        await page.UnrouteAllAsync();
        await Button(alert, "Try again").ClickAsync();
        await Expect(Gist(page)).ToContainTextAsync("You: Watch");
        Assert.Equal("watch", (await Api.GetItemAsync(_id, Ct)).OwnersVerdict);
    }
}
