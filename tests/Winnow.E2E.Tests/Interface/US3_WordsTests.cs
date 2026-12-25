using System.Collections.Concurrent;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US3: words that are typed are never lost, and never saved before Save (FR-024 to FR-025b, SC-004).</summary>
public sealed class US3_WordsTests : InterfaceTest
{
    private const string Typed = "The tables matter more than the talk";

    private string _id = string.Empty;
    private string _other = string.Empty;

    private async Task<IPage> OpenRatedAsync(string engine, string screen = Screens.Laptop)
    {
        StartApp();
        _other = await App.SeedGistAsync("bbbbbbbbbbb", "The other one", additions: [], cancellationToken: Ct);
        _id = await App.SeedGistAsync("aaaaaaaaaaa", "The open one", additions: [], cancellationToken: Ct);
        await Api.RateAsync(_id, "skim", Ct);
        return await OpenAsync(engine, screen, $"/items/{_id}");
    }

    private async Task<string> SavedWordsAsync() => (await Api.GetRatingsAsync(Ct)).Ratings.Single().Words ?? string.Empty;

    private static async Task TypeAsync(IPage page, string text = Typed)
    {
        await Words(page).ClickAsync();
        await Words(page).PressSequentiallyAsync(text);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US3_S1_A_live_update_leaves_words_focus_and_cursor_and_Save_saves_them(string engine, string screen)
    {
        var page = await OpenRatedAsync(engine, screen);
        App.Llm.ReturnsVerdict("watch", "The new reason.");
        await TypeAsync(page);
        await Words(page).EvaluateAsync("e => e.setSelectionRange(4, 10)");

        await Api.SuggestAgainAsync(_id, Ct); // on another device
        await Expect(Gist(page)).ToContainTextAsync("The new reason.");
        await Api.RateAsync(_id, "watch", Ct, reasons: ["needed_the_detail"]);
        await Expect(Button(Gist(page), "Needed the detail")).ToHaveAttributeAsync("aria-pressed", "true");

        await Expect(Words(page)).ToHaveValueAsync(Typed);
        await Expect(Words(page)).ToBeFocusedAsync();
        Assert.Equal("tables", await Words(page).EvaluateAsync<string>("e => e.value.slice(e.selectionStart, e.selectionEnd)"));
        await Expect(Gist(page)).ToContainTextAsync("Not saved yet");
        Assert.Equal(string.Empty, await SavedWordsAsync());

        await Button(Gist(page), "Save").ClickAsync(); // nothing was typed after the update
        await Expect(Gist(page).GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(Typed, await SavedWordsAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task SC004_An_update_just_after_the_last_letter_loses_none(string engine)
    {
        var page = await OpenRatedAsync(engine);
        App.Llm.ReturnsVerdict("watch", "The new reason.");
        await TypeAsync(page, "The tables matte");

        var update = Api.SuggestAgainAsync(_id, Ct);
        await page.Keyboard.TypeAsync("r");
        await update;
        await Expect(Gist(page)).ToContainTextAsync("The new reason.");

        await Expect(Words(page)).ToHaveValueAsync("The tables matter");
        await Button(Gist(page), "Save").ClickAsync();
        await Expect(Gist(page).GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal("The tables matter", await SavedWordsAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S2_A_tap_is_saved_at_once_and_the_words_only_with_Save(string engine)
    {
        ConcurrentQueue<string> sent = new();
        var page = await OpenRatedAsync(engine);
        page.Request += (_, request) => sent.Enqueue($"{request.Method} {request.Url} {request.PostData}");
        await TypeAsync(page);

        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Gist(page)).ToContainTextAsync("You: Watch");
        await Button(Gist(page), "Not my interest").ClickAsync();
        await Expect(Button(Gist(page), "Not my interest")).ToHaveAttributeAsync("aria-pressed", "true");
        await Button(Gist(page), "I watched it").ClickAsync();
        await Expect(Button(Gist(page), "I watched it")).ToHaveAttributeAsync("aria-pressed", "true");
        await Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 }).ClickAsync(); // leaves the field

        await UntilAsync(async () => (await Api.GetRatingsAsync(Ct)).Ratings.Single() is { Verdict: "watch", Watched: true, Reasons.Count: 1 }, "the taps were saved");
        Assert.Equal(string.Empty, await SavedWordsAsync());
        await Expect(Words(page)).ToHaveValueAsync(Typed);
        await Expect(Gist(page)).ToContainTextAsync("Not saved yet");
        Assert.Contains(sent, s => s.StartsWith("PUT", StringComparison.Ordinal));
        Assert.DoesNotContain(sent, s => s.Contains("tables", StringComparison.Ordinal));

        // Nor does the browser keep them. Only Vue Router writes there, about how far a page was scrolled.
        var kept = await page.EvaluateAsync<string[]>(
            "async () => [JSON.stringify([{ ...localStorage }, { ...sessionStorage }, history.state, document.cookie, location.href]), Object.keys(localStorage) + '', Object.keys(sessionStorage) + '', (await indexedDB.databases()).length + '']");
        Assert.DoesNotContain("tables", kept[0], StringComparison.Ordinal);
        Assert.Equal(string.Empty, kept[1]);
        Assert.Contains(kept[2], new[] { string.Empty, "vue-router:scroll" });
        Assert.Equal("0", kept[3]);

        await Button(Gist(page), "Save").ClickAsync();
        await Expect(Gist(page).GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(Typed, await SavedWordsAsync());
        Assert.Equal(["not_my_interest"], (await Api.GetRatingsAsync(Ct)).Ratings.Single().Reasons);
    }

    public static TheoryData<string, string, string> WaysToLeave()
    {
        TheoryData<string, string, string> all = [];
        foreach (var engine in Browsers.Chosen)
        {
            all.Add(engine, Screens.Laptop, "another gist");
            all.Add(engine, Screens.Laptop, "another page");
            all.Add(engine, Screens.Laptop, "a known link");
            all.Add(engine, Screens.Laptop, "Back");
            all.Add(engine, Screens.Tablet, "the list over the page");
            all.Add(engine, Screens.Phone, "Back");
            all.Add(engine, Screens.Phone, "the way back in the bar");
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(WaysToLeave))]
    public async Task US3_S3_Leaving_asks_and_staying_changes_nothing(string engine, string screen, string way)
    {
        var page = await OpenRatedAsync(engine, screen);
        if (way == "Back")
        {
            await page.GotoAsync("/");
            await Rows(page).Filter(new() { HasText = "The open one" }).GetByRole(AriaRole.Link).ClickAsync();
        }

        await MarkPageAsync(page);

        // Nothing is asked while nothing is unsaved: also not after words were typed and taken back.
        await TypeAsync(page, "x");
        await Words(page).PressAsync("Backspace");
        await LeaveAsync(page, way);
        await Expect(page).Not.ToHaveURLAsync($"{Address}/items/{_id}");
        await Expect(LeaveQuestion(page)).ToHaveCountAsync(0);
        await ReturnAsync(page, way);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{_id}");

        await TypeAsync(page);
        await LeaveAsync(page, way);
        await Expect(LeaveQuestion(page)).ToBeVisibleAsync();
        await Expect(Button(LeaveQuestion(page), "Stay")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(LeaveQuestion(page)).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{_id}");
        await Expect(Words(page)).ToHaveValueAsync(Typed);
        await Expect(Gist(page)).ToContainTextAsync("Not saved yet");

        await LeaveAsync(page, way);
        await Button(LeaveQuestion(page), "Leave without saving").ClickAsync();
        await Expect(page).Not.ToHaveURLAsync($"{Address}/items/{_id}");
        await ReturnAsync(page, way);
        await Expect(Words(page)).ToHaveValueAsync(string.Empty);
        Assert.Equal(string.Empty, await SavedWordsAsync());
        await AssertNotReloadedAsync(page);
    }

    private static async Task LeaveAsync(IPage page, string way)
    {
        switch (way)
        {
            case "another gist":
                await Rows(page).Filter(new() { HasText = "The other one" }).GetByRole(AriaRole.Link).ClickAsync();
                break;
            case "another page":
                await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Taste" }).ClickAsync();
                break;
            case "a known link":
                await AddAsync(page, "https://youtu.be/bbbbbbbbbbb");
                break;
            case "Back":
                await page.EvaluateAsync("history.back()"); // Playwright's own way back waits for a page that does not come
                break;
            case "the list over the page":
                await Button(page, "Show the list").ClickAsync();
                await page.GetByRole(AriaRole.Dialog, new() { Name = "Library" }).GetByRole(AriaRole.Link, new() { Name = "The other one" }).ClickAsync();
                break;
            default:
                await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Library" }).ClickAsync();
                break;
        }
    }

    private static Task ReturnAsync(IPage page, string way) => page.EvaluateAsync(way == "Back" ? "history.forward()" : "history.back()");

    [Theory]
    [EveryEngine]
    public async Task US3_S3_Pressing_Back_twice_still_stays_at_the_right_address(string engine)
    {
        var page = await OpenRatedAsync(engine);
        await page.GotoAsync("/taste");
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Winnow" }).ClickAsync();
        await Rows(page).Filter(new() { HasText = "The open one" }).GetByRole(AriaRole.Link).ClickAsync();
        await TypeAsync(page);

        await page.EvaluateAsync("window.moves = 0; addEventListener('popstate', () => window.moves++)");
        await page.EvaluateAsync("history.back()");
        await Expect(LeaveQuestion(page)).ToBeVisibleAsync();
        await page.EvaluateAsync("history.back()");
        await UntilAsync(() => page.EvaluateAsync<bool>("window.moves >= 2"), "the browser went back once more");
        await Button(LeaveQuestion(page), "Stay").ClickAsync();

        await Expect(LeaveQuestion(page)).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{_id}");
        await Expect(Words(page)).ToHaveValueAsync(Typed);
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S3_Reloading_and_closing_bring_up_the_browsers_own_question(string engine)
    {
        List<string> asked = [];
        var page = await OpenRatedAsync(engine);
        page.Dialog += async (_, dialog) =>
        {
            asked.Add(dialog.Type);
            await dialog.AcceptAsync();
        };
        await page.ReloadAsync();
        await Expect(Words(page)).ToHaveValueAsync(string.Empty);
        Assert.Empty(asked);

        await TypeAsync(page);
        await page.ReloadAsync();
        await Expect(Words(page)).ToHaveValueAsync(string.Empty);
        Assert.Equal(["beforeunload"], asked);

        await TypeAsync(page);
        await page.CloseAsync(new() { RunBeforeUnload = true });
        await UntilAsync(() => Task.FromResult(asked.Count == 2), "the browser asked before closing");
        Assert.Equal(string.Empty, await SavedWordsAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S3_Deleting_the_gist_asks_only_once(string engine)
    {
        var page = await OpenRatedAsync(engine);
        await TypeAsync(page);

        await Button(Gist(page), "Delete").ClickAsync();
        await Button(page.GetByRole(AriaRole.Dialog), "Delete").ClickAsync();

        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        Assert.Equal(string.Empty, await SavedWordsAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S8_What_was_not_saved_says_so_keeps_what_was_entered_and_can_be_tried_again(string engine)
    {
        Expected.AddRange(["Failed to load resource", "due to access control checks", "ERR_FAILED"]);
        var page = await OpenRatedAsync(engine);
        await page.RouteAsync("**/api/v1/items**", route => route.Request.Method == "GET" ? route.ContinueAsync() : route.AbortAsync());
        await page.RouteAsync("**/api/v1/items/**", route => route.Request.Method == "GET" ? route.ContinueAsync() : route.AbortAsync());

        // Words
        await TypeAsync(page);
        await Button(Gist(page), "Save").ClickAsync();
        var field = Gist(page).Locator(".draft");
        await Expect(field).ToContainTextAsync("Not saved");
        await Expect(field).ToContainTextAsync("Winnow cannot be reached.");
        await Expect(Words(page)).ToHaveValueAsync(Typed);

        // A tap: the button goes back to what is saved.
        await Button(Gist(page), "Watch").ClickAsync();
        var alert = Gist(page).Locator(".rating").GetByRole(AriaRole.Alert).Filter(new() { HasText = "Try again" });
        await Expect(alert).ToContainTextAsync("Not saved. Winnow cannot be reached.");
        await Expect(Button(Gist(page), "Skim")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Rows(page).First).ToContainTextAsync("You: Skim");

        // A link and a deletion
        await AddAsync(page, "https://youtu.be/ccccccccccc");
        await Expect(page.Locator("header").GetByRole(AriaRole.Alert)).ToHaveTextAsync("Winnow cannot be reached.");
        await Expect(page.GetByLabel("Paste a YouTube link")).ToHaveValueAsync("https://youtu.be/ccccccccccc");
        await Button(Gist(page), "Delete").ClickAsync();
        await Button(page.GetByRole(AriaRole.Dialog), "Delete").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToContainTextAsync("Not deleted. Winnow cannot be reached.");
        await Button(page.GetByRole(AriaRole.Dialog), "Cancel").ClickAsync();
        Assert.Equal(string.Empty, await SavedWordsAsync());

        await page.UnrouteAllAsync();
        await Button(alert, "Try again").ClickAsync();
        await Expect(Gist(page)).ToContainTextAsync("You: Watch");
        await Expect(Words(page)).ToHaveValueAsync(Typed);
        await Button(field, "Save").ClickAsync();
        await Expect(field.GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(Typed, await SavedWordsAsync());
    }
}
