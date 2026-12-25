using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US3: what is on the screen is the current state, also after a lost connection or session (FR-023, FR-026, FR-027, FR-031).</summary>
public sealed class US3_ConnectionTests : InterfaceTest
{
    /// <summary>SC-006: after coming back to a page.</summary>
    private const float AfterReturning = 5_000;

    private static readonly string[] LostConnection =
        ["Failed to load resource", "ERR_", "Bad Gateway", "NetworkError", "can’t establish a connection", "was interrupted", "due to access control checks", "Could not connect", "Load failed", "network connection was lost"];

    private Line TheLine { get; } = new();

    protected override string Through(string address) => TheLine.To(address).Address;

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            TheLine.Dispose();
        }
    }

    private static ILocator Row(IPage page, string title) => Rows(page).Filter(new() { HasText = title });

    private static ILocator Title(IPage page) => Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 });

    private static ILocator Notice(IPage page) => page.GetByRole(AriaRole.Banner).GetByText("No connection. Trying again…");

    private static ILocator SignedOut(IPage page) => page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "You have been signed out." });

    private Task<string> SeedAsync(string title, string video = "aaaaaaaaaaa")
    {
        StartApp();
        return App.SeedGistAsync(video, title, additions: [], cancellationToken: Ct);
    }

    /// <summary>What happens to the library while the page does not hear of it.</summary>
    private async Task ChangeEverythingAsync(string id, string deleted)
    {
        App.Captions.For("ccccccccccc", Captions("The new one"));
        App.Llm.Returns(GistOutput());
        var added = await Api.SubmitLinkAsync("https://youtu.be/ccccccccccc", Ct).ItemIdAsync();
        await UntilAsync(async () => (await Api.GetItemAsync(added, Ct)).Status == "done", "the new gist was there");
        App.Llm.ReturnsVerdict("skip", "The new reason.");
        await Api.SuggestAgainAsync(id, Ct);
        await UntilAsync(async () => (await Api.GetItemAsync(id, Ct)).Gist!.Suggestion!.Reason == "The new reason.", "the new suggestion was there");
        await Api.DeleteGistAsync(deleted, Ct);
    }

    private static async Task ShowsTheChangesAsync(IPage page)
    {
        await Expect(Rows(page).First).ToContainTextAsync("The new one", new() { Timeout = AfterReturning });
        await Expect(Rows(page).First).ToContainTextAsync("Suggestion: ", new() { Timeout = AfterReturning });
        await Expect(Gist(page)).ToContainTextAsync("The new reason.", new() { Timeout = AfterReturning });
        await Expect(Row(page, "The open one")).ToContainTextAsync("Suggestion: Skip");
        await Expect(Row(page, "Deleted meanwhile")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S5_A_page_from_the_background_shows_what_happened_meanwhile(string engine)
    {
        var deleted = await SeedAsync("Deleted meanwhile", "bbbbbbbbbbb");
        var id = await SeedAsync("The open one");
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await MarkPageAsync(page);

        await TurnAsync(page, hidden: true);
        await ChangeEverythingAsync(id, deleted);
        await Expect(Rows(page)).ToHaveCountAsync(2); // it does not listen in the background
        await TurnAsync(page, hidden: false);

        await ShowsTheChangesAsync(page);
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine(false)]
    [EveryEngine(true)]
    public async Task US3_S5_After_a_lost_connection_the_page_says_so_and_goes_on_by_itself(string engine, bool answers502)
    {
        Expected.AddRange(LostConnection);
        var deleted = await SeedAsync("Deleted meanwhile", "bbbbbbbbbbb");
        var id = await SeedAsync("The open one");
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(Title(page)).ToHaveTextAsync("The open one");
        await MarkPageAsync(page);

        if (answers502)
        {
            TheLine.AnswerBadGateway();
        }
        else
        {
            TheLine.Cut();
        }

        await Expect(Notice(page)).ToBeVisibleAsync(new() { Timeout = 10_000 });
        await Expect(Title(page)).ToHaveTextAsync("The open one"); // what was read stays
        await ChangeEverythingAsync(id, deleted);
        TheLine.Mend();

        await ShowsTheChangesAsync(page);
        await Expect(Notice(page)).ToHaveCountAsync(0);
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task A_connection_that_only_looks_open_is_noticed_by_its_silence(string engine)
    {
        Expected.AddRange(LostConnection);
        App.WithSetting("Winnow:EventHeartbeatSeconds", "1");
        var deleted = await SeedAsync("Deleted meanwhile", "bbbbbbbbbbb");
        var id = await SeedAsync("The open one");
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await Expect(Rows(page)).ToHaveCountAsync(2);

        TheLine.GoSilent();
        await ChangeEverythingAsync(id, deleted);

        await ShowsTheChangesAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task What_cannot_be_loaded_says_so_and_can_be_tried_again(string engine)
    {
        Expected.AddRange(LostConnection);
        await SeedAsync("The other one", "bbbbbbbbbbb");
        await SeedAsync("The open one");
        var page = await OpenAsync(engine, Screens.Laptop);
        await Expect(Rows(page)).ToHaveCountAsync(2);

        TheLine.Cut();
        await Row(page, "The open one").GetByRole(AriaRole.Link).ClickAsync();
        await Expect(Title(page)).ToHaveTextAsync("The open one"); // known from the list
        var failed = Gist(page).GetByRole(AriaRole.Alert);
        await Expect(failed).ToContainTextAsync("This gist could not be loaded. Winnow cannot be reached.", new() { Timeout = 10_000 });
        TheLine.Mend();
        await Button(failed, "Try again").Or(Gist(page).GetByText("TL;DR of The open one.")).First.ClickAsync(); // it may have come by itself

        await Expect(Gist(page)).ToContainTextAsync("TL;DR of The open one.");
        await Expect(failed).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task Late_answers_do_not_undo_what_came_in_since(string engine)
    {
        App.Captions.For("aaaaaaaaaaa", Captions("The new one"));
        App.Llm.Returns(GistOutput());
        await SeedAsync("The old one", "bbbbbbbbbbb");
        var page = await OpenAsync(engine, Screens.Laptop);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        var late = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/api/v1/items", async route =>
        {
            var answer = await route.FetchAsync();
            await late.Task;
            await route.FulfillAsync(new() { Response = answer });
            answered.SetResult();
        });

        await AddAsync(page, "https://youtu.be/aaaaaaaaaaa");
        await Expect(Row(page, "The new one")).ToContainTextAsync("Suggestion: Watch");
        late.SetResult(); // it says "queued"
        await answered.Task;
        await Expect(page.GetByLabel("Paste a YouTube link")).ToHaveValueAsync(string.Empty);

        await Expect(Row(page, "The new one")).ToContainTextAsync("Suggestion: Watch");
        await Expect(Rows(page)).ToHaveCountAsync(2);
    }

    [Theory]
    [EveryEngine]
    public async Task Of_two_gists_chosen_quickly_the_last_one_is_shown(string engine)
    {
        var first = await SeedAsync("The first one", "bbbbbbbbbbb");
        var second = await SeedAsync("The second one");
        var page = await OpenAsync(engine, Screens.Laptop);
        var late = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync($"**/api/v1/items/{first}*", async route =>
        {
            await late.Task;
            await route.ContinueAsync();
        });

        await Row(page, "The first one").GetByRole(AriaRole.Link).ClickAsync();
        await Row(page, "The second one").GetByRole(AriaRole.Link).ClickAsync();
        await Expect(Gist(page)).ToContainTextAsync("TL;DR of The second one.");
        late.SetResult();

        await Expect(page).ToHaveURLAsync($"{Address}/items/{second}");
        await Expect(Gist(page)).ToContainTextAsync("TL;DR of The second one.");
        await Expect(Title(page)).ToHaveTextAsync("The second one");
        await Expect(page.Locator(".transcript li").First).ToBeVisibleAsync();
    }

    [Theory]
    [EveryEngine]
    public async Task A_link_that_is_answered_late_does_not_take_the_owner_away_from_what_they_opened_since(string engine)
    {
        await SeedAsync("The known one", "bbbbbbbbbbb");
        var chosen = await SeedAsync("The chosen one");
        var page = await OpenAsync(engine, Screens.Laptop);
        var late = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/api/v1/items", async route =>
        {
            await late.Task;
            await route.ContinueAsync();
        });

        await AddAsync(page, "https://youtu.be/bbbbbbbbbbb");
        await Row(page, "The chosen one").GetByRole(AriaRole.Link).ClickAsync();
        await Expect(Title(page)).ToHaveTextAsync("The chosen one");
        late.SetResult();

        await Expect(page.GetByLabel("Paste a YouTube link")).ToHaveValueAsync(string.Empty);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{chosen}");
    }

    [Theory]
    [EveryEngine]
    public async Task A_gist_deleted_elsewhere_stays_with_the_words_until_the_owner_does_something_with_it(string engine)
    {
        Expected.Add("404");
        var id = await SeedAsync("The open one");
        await Api.RateAsync(id, "skim", Ct);
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await Words(page).ClickAsync();
        await Words(page).PressSequentiallyAsync("Half a thought");

        await Api.DeleteGistAsync(id, Ct);
        await Expect(Rows(page)).ToHaveCountAsync(0);
        await Expect(Words(page)).ToHaveValueAsync("Half a thought");
        await Expect(Words(page)).ToBeFocusedAsync();

        await Button(Gist(page), "Save").ClickAsync();
        await Expect(Title(page)).ToHaveTextAsync("This gist was deleted");
        await Gist(page).GetByRole(AriaRole.Link, new() { Name = "library" }).ClickAsync(); // and nobody asks about the words
        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(LeaveQuestion(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task A_tap_in_a_second_window_does_not_overwrite_newer_words(string engine)
    {
        var id = await SeedAsync("The open one");
        await Api.RateAsync(id, "skim", Ct);
        var first = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        var second = await OpenAsync(first.Context, $"/items/{id}");
        await Expect(Words(second)).ToBeVisibleAsync();

        await Words(first).FillAsync("What the first window says");
        await Button(Gist(first), "Save").ClickAsync();
        await Expect(Words(second)).ToHaveValueAsync("What the first window says", new() { Timeout = Soon });
        await Button(Gist(second), "Watch").ClickAsync();

        await Expect(Gist(first)).ToContainTextAsync("You: Watch", new() { Timeout = Soon });
        var rating = (await Api.GetRatingsAsync(Ct)).Ratings.Single();
        Assert.Equal(("watch", "What the first window says"), (rating.Verdict, rating.Words));
    }

    [Theory]
    [EveryEngine]
    public async Task After_an_update_of_Winnow_the_next_gist_comes_with_the_new_interface(string engine)
    {
        Expected.AddRange(LostConnection);
        await SeedAsync("The other one", "bbbbbbbbbbb");
        var id = await SeedAsync("The open one");
        await Api.RateAsync(id, "skim", Ct);
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        await MarkPageAsync(page);
        await Words(page).ClickAsync();
        await Words(page).PressSequentiallyAsync("Half a thought");
        var told = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/api/v1/events", async route =>
        {
            await route.FulfillAsync(new() { ContentType = "text/event-stream", Body = "event: ready\ndata: {\"heartbeatSeconds\":15,\"interfaceVersion\":\"another\"}\n\n" });
            told.TrySetResult();
        });
        TheLine.Cut();
        TheLine.Mend();
        await told.Task;
        await Expect(Words(page)).ToHaveValueAsync("Half a thought"); // it waits
        await AssertNotReloadedAsync(page);

        await Row(page, "The other one").GetByRole(AriaRole.Link).ClickAsync();
        await Button(LeaveQuestion(page), "Leave without saving").ClickAsync();

        await Expect(Title(page)).ToHaveTextAsync("The other one");
        await UntilAsync(async () => !await page.EvaluateAsync<bool>("window.notReloaded === true"), "the page was loaded again");
        await Expect(Title(page)).ToHaveTextAsync("The other one");
        await page.GoBackAsync(new() { WaitUntil = WaitUntilState.Commit });
        await Expect(Title(page)).ToHaveTextAsync("The open one");
    }

    private static async Task SignInAsync(IPage page)
    {
        await page.GetByLabel("Username").FillAsync(FormsCopy.Username);
        await page.GetByLabel("Password").FillAsync(FormsCopy.Password);
        await Button(page, "Sign in").ClickAsync();
    }

    /// <summary>A gist that is rated and open, on a copy with a username and password.</summary>
    private async Task<(string Id, IPage Page)> OpenSignedInAsync(string engine, string screen = Screens.Laptop)
    {
        Expected.AddRange(LostConnection);
        Expected.Add("401");
        App.WithFormsSignIn();
        var id = await SeedAsync("The open one");
        var context = await NewContextAsync(engine, Screens.Named(screen).Options(engine));
        var page = await context.NewPageAsync();
        await page.GotoAsync($"/items/{id}");
        await SignInAsync(page);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
        await Button(Gist(page), "Agree").ClickAsync();
        await Expect(Gist(page)).ToContainTextAsync("You: Watch");
        return (id, page);
    }

    [Theory]
    [EveryEngine]
    public async Task US3_S9_Without_a_session_the_page_with_words_stays_until_the_owner_signs_in_and_then_goes_on(string engine)
    {
        var (id, page) = await OpenSignedInAsync(engine);
        await MarkPageAsync(page);
        await Words(page).ClickAsync();
        await Words(page).PressSequentiallyAsync("Half a thought");

        await page.Context.ClearCookiesAsync();
        TheLine.Cut(); // a stream is not asked for its session again while it lasts
        TheLine.Mend();
        await Expect(SignedOut(page)).ToBeVisibleAsync(new() { Timeout = 10_000 });
        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
        await Expect(Words(page)).ToHaveValueAsync("Half a thought");
        await Button(Gist(page), "Save").ClickAsync();
        await Expect(Gist(page).Locator(".draft")).ToContainTextAsync("Not saved.");

        var tab = await page.RunAndWaitForPopupAsync(() => SignedOut(page).GetByRole(AriaRole.Link, new() { Name = "Sign in" }).ClickAsync());
        await SignInAsync(tab);
        await Expect(tab).ToHaveURLAsync($"{Address}/items/{id}");
        await tab.CloseAsync();
        await page.EvaluateAsync("dispatchEvent(new Event('focus'))"); // Playwright's pages always have the focus

        await Expect(SignedOut(page)).ToHaveCountAsync(0);
        await Expect(Words(page)).ToHaveValueAsync("Half a thought");
        await Button(Gist(page), "Save").ClickAsync();
        await Expect(Gist(page).Locator(".draft").GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();
        await AssertNotReloadedAsync(page);
        await page.ReloadAsync();
        await Expect(Words(page)).ToHaveValueAsync("Half a thought");
    }

    /// <summary>The notice stays in sight, and what stands under it can be scrolled out from there.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task The_notice_of_an_ended_session_hides_nothing_for_good(string engine, string screen)
    {
        var (_, page) = await OpenSignedInAsync(engine, screen);
        await Words(page).FillAsync("Half a thought");
        await page.Context.ClearCookiesAsync();
        await Button(Gist(page), "Save").ClickAsync();
        await Expect(SignedOut(page)).ToBeInViewportAsync(new() { Ratio = 1 });

        await page.EvaluateAsync("document.querySelectorAll('.gist-column').forEach(e => e.scrollTo(0, 1e6)); document.scrollingElement.scrollTo(0, 1e6)");

        await Expect(SignedOut(page)).ToBeInViewportAsync(new() { Ratio = 1 });
        var delete = await Button(Gist(page), "Delete").BoundingBoxAsync();
        var notice = await SignedOut(page).BoundingBoxAsync();
        Assert.True(delete!.Y + delete.Height <= notice!.Y, $"Delete ends at {delete.Y + delete.Height}, the notice begins at {notice.Y}.");
        if (screen != Screens.Phone)
        {
            Assert.Equal(0, await page.EvaluateAsync<int>(ScrollsBehind)); // the columns make room for it
        }
    }

    [Theory]
    [EveryEngine]
    public async Task FR031_Without_a_session_and_nothing_unsaved_the_sign_in_comes_and_leads_back(string engine)
    {
        var (id, page) = await OpenSignedInAsync(engine);

        await page.Context.ClearCookiesAsync();
        try
        {
            await Button(Gist(page), "Skim").ClickAsync(new() { Timeout = 5000 });
        }
        catch (TimeoutException)
        {
            // The page was already on its way: something it was still reading after the rating was refused before the click.
        }

        await Expect(page).ToHaveURLAsync(new Regex("/login\\?returnUrl="));
        await SignInAsync(page);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
        await Expect(Gist(page)).ToContainTextAsync("You: Watch");
    }
}
