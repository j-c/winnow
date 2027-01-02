using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>
/// Brings the interface into every state of contracts/ui.md, one after the other, so that a test can look at each of them. A new state
/// belongs here, and then every rule for all states is tested on it.
/// </summary>
public abstract class EveryStateTest : InterfaceTest
{
    private const string LongWord = "AWordWithoutAnySpacesThatIsWiderThanTheWholeScreenOfASmallPhoneHeldUpright";

    private readonly ManualResetEventSlim _captions = new(false);
    private readonly ManualResetEventSlim _suggestion = new(false);
    private readonly ManualResetEventSlim _check = new(false);
    private readonly ManualResetEventSlim _gist = new(false);

    protected EveryStateTest() => Player = new StandIn();

    public override async ValueTask DisposeAsync()
    {
        _captions.Set();
        _suggestion.Set();
        _check.Set();
        _gist.Set();
        await base.DisposeAsync();
        _captions.Dispose();
        _suggestion.Dispose();
        _check.Dispose();
        _gist.Dispose();
        GC.SuppressFinalize(this);
    }

    private static ILocator Dialog(IPage page) => page.GetByRole(AriaRole.Dialog);

    private static ILocator Text(IPage page, string text) => page.Locator("#content").GetByText(text);

    /// <summary>Every page and state behind the sign-in, on a copy without protection.</summary>
    protected async Task WalkAsync(string engine, Screen screen, Func<IPage, string, Task> look)
    {
        Expected.AddRange(["404", "500", "Failed to load", "ERR_FAILED", "NetworkError", "due to access control checks", "can’t establish a connection", "/api/v1/"]);
        StartApp();
        var page = await OpenAsync(engine, screen);

        async Task OpenAsync2(string path)
        {
            await page.GotoAsync("about:blank"); // so that an address with # is a new visit too
            await page.GotoAsync(path);
        }

        // Without anything in it
        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        await look(page, "an empty library");
        await OpenAsync2("/?ask=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3Daqz-KE-bpKQ");
        await Expect(page.Locator(".add-said")).ToContainTextAsync("does not know who sent this link");
        await look(page, "a library with a link that somebody sent");
        await OpenAsync2("/?novideo=" + LongWord);
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("There is no YouTube video in this.");
        await look(page, "a library to which something without a video was shared");
        await OpenAsync2("/settings");
        await Expect(page.Locator(".settings-list").First).ToBeVisibleAsync();
        await look(page, "the settings");
        await OpenAsync2("/settings/ratings");
        await Expect(Text(page, "None yet.")).ToBeVisibleAsync();
        await look(page, "the page of the ratings without any");
        var android = screen.Options(engine);
        android.UserAgent = Screens.Android;
        var installable = await OpenAsync(await NewContextAsync(engine, android), "/settings/integrations");
        await OfferInstallingAsync(installable);
        await Expect(Button(installable, "Install Winnow")).ToBeVisibleAsync();
        await look(installable, "the settings when Winnow can be installed");
        await installable.CloseAsync();
        await OpenAsync2("/taste/check");
        await Expect(Text(page, "You have not rated anything yet")).ToBeVisibleAsync();
        await look(page, "a check with nothing rated");
        await OpenAsync2("/nothing/here");
        await Expect(Text(page, "There is no such page")).ToBeVisibleAsync();
        await look(page, "no such page");

        var full = await SeedAsync();

        // Loading, and not loaded
        var held = new TaskCompletionSource();
        async Task HoldAsync(IRoute route)
        {
            await held.Task;
            await route.ContinueAsync();
        }

        Func<IRoute, Task> hold = HoldAsync;
        await page.RouteAsync("**/api/v1/**", hold);
        await OpenAsync2("/");
        await Expect(page.GetByText("Loading…").First).ToBeVisibleAsync();
        await look(page, "the library while it loads");
        held.SetResult();
        await Expect(page.Locator("#content").GetByRole(AriaRole.Heading).First).ToBeAttachedAsync();
        await page.UnrouteAsync("**/api/v1/**", hold);

        Func<IRoute, Task> refuse = route => route.FulfillAsync(new() { Status = 500, Body = "{}" });
        await page.RouteAsync("**/api/v1/items**", refuse);
        await page.RouteAsync("**/api/v1/items/**", refuse);
        await OpenAsync2("/");
        await Expect(page.GetByText("The library could not be loaded.")).ToBeVisibleAsync();
        await look(page, "a library that cannot be loaded");
        await OpenAsync2("/items/" + full);
        await Expect(Text(page, "This gist could not be loaded.")).ToBeVisibleAsync();
        await look(page, "a gist that cannot be loaded");
        await page.UnrouteAsync("**/api/v1/items**", refuse);
        await page.UnrouteAsync("**/api/v1/items/**", refuse);

        await WalkSearchAsync(page, OpenAsync2, state => look(page, state));

        // A gist with everything
        await OpenAsync2("/items/" + full);
        await Expect(SuggestionButton(page)).ToBeVisibleAsync();
        await look(page, "a gist");
        await Dots(page).ClickAsync();
        await Expect(Choice(page, "Delete")).ToBeVisibleAsync();
        await look(page, "a gist with its menu open");
        await page.Keyboard.PressAsync("Escape");
        await OpenSuggestionAsync(page);
        await look(page, "a gist with the reason of its suggestion and the choice of a verdict");
        await OpenAboutAsync(page);
        if (await page.Locator(".gist-column .fold-button").CountAsync() > 1)
        {
            await page.Locator(".gist-column .fold-button").First.ClickAsync(); // on a phone the transcript is closed
        }

        await Expect(page.Locator(".transcript li").First).ToBeVisibleAsync();
        await Button(Gist(page), "Skip").ClickAsync();
        await Button(Gist(page), "Not my interest").ClickAsync();
        await Expect(Gist(page).GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();
        await look(page, "a gist with everything open, rated");

        Func<IRoute, Task> cut = route => route.Request.Method == "GET" ? route.ContinueAsync() : route.AbortAsync();
        await page.RouteAsync("**/api/v1/items/**", cut);
        await Button(Gist(page), "Skim").ClickAsync();
        await Expect(Gist(page).Locator(".suggestion").GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await look(page, "a rating that is not saved");
        await page.UnrouteAsync("**/api/v1/items/**", cut);
        await Button(Gist(page), "Try again").ClickAsync();
        await Expect(Gist(page).GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();

        await ChooseAsync(page, "Delete");
        await Expect(Dialog(page)).ToContainTextAsync("Your rating is kept");
        await look(page, "the question before deleting a rated gist");
        await Button(Dialog(page), "Cancel").ClickAsync();

        await WalkPlayerAsync(page, full, () => OpenAsync2("/items/" + full), state => look(page, state));

        // A suggestion that is made again
        App.Llm.ReturnsVerdictAfter(_suggestion, "skip", "Slow.").FailsVerdict(LlmErrorKind.InvalidOutput);
        await ChooseAsync(page, "Suggest again");
        await Expect(Gist(page).GetByText("Making a new suggestion…")).ToBeVisibleAsync();
        await look(page, "a suggestion that is made again");
        _suggestion.Set();
        await Expect(Gist(page).GetByText("Making a new suggestion…")).ToHaveCountAsync(0);
        await ChooseAsync(page, "Suggest again");
        await UntilAsync(
            async () =>
            {
                App.Time.Advance(TimeSpan.FromMinutes(2)); // Winnow's own pauses between tries
                return (await Api.GetItemAsync(full, Ct)).Gist!.SuggestionState == "failed";
            },
            "the suggestion failed");
        await Expect(Gist(page).GetByText("Winnow could not make a new suggestion.")).ToBeVisibleAsync();
        await look(page, "a suggestion that failed");

        // A gist that is made again
        App.Llm.Returns(_ =>
        {
            _gist.Wait(TimeSpan.FromSeconds(120), CancellationToken.None);
            return GistOutput();
        });
        await ChooseAsync(page, "Reprocess");
        await Expect(Gist(page).GetByText("Making this gist again…")).ToBeVisibleAsync();
        await look(page, "a gist that is made again");
        App.Llm.FailsVerdict(LlmErrorKind.InvalidOutput).Fails(LlmErrorKind.InvalidOutput).Fails(LlmErrorKind.InvalidOutput);
        _gist.Set();
        await UntilAsync(
            async () =>
            {
                App.Time.Advance(TimeSpan.FromMinutes(2)); // Winnow's own pauses between tries
                return (await Api.GetItemAsync(full, Ct)).Gist!.ReprocessState == "failed";
            },
            "the reprocessing failed");
        await Expect(Gist(page).GetByText("This gist could not be made again.")).ToBeVisibleAsync();
        await look(page, "a gist that could not be made again");

        // Items without a gist
        var gone = await App.SeedGistAsync("ggggggggggg", "Deleted elsewhere", additions: [], cancellationToken: Ct);
        await OpenAsync2("/items/" + gone);
        await OpenSuggestionAsync(page);
        await Api.DeleteGistAsync(gone, Ct);
        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Text(page, "This gist was deleted")).ToBeVisibleAsync();
        await look(page, "a gist that was deleted elsewhere");
        await OpenAsync2("/items/" + gone);
        await Expect(Text(page, "There is no such gist")).ToBeVisibleAsync();
        await look(page, "no such gist");
        App.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.ProviderUnavailable, "The language model service could not be reached."));
        var failed = await Api.SubmitLinkAsync("https://youtu.be/fffffffffff", Ct).ItemIdAsync();
        await FailForGoodAsync(failed);
        await OpenAsync2("/items/" + failed);
        await Expect(Text(page, "Couldn't make a gist")).ToBeVisibleAsync();
        await look(page, "a video that failed");

        // Taste
        await Api.RateAsync(full, "skip", Ct, reasons: ["gist_was_enough", "not_my_interest"], words: LongWord);
        await OpenAsync2("/settings/system");
        await page.GetByLabel("What is worth your time?").FillAsync(" ");
        await Button(page, "Save").ClickAsync();
        await Expect(Text(page, "Not saved. An empty description")).ToBeVisibleAsync();
        await look(page, "the settings with an empty description");
        await page.GetByRole(AriaRole.Link, new() { NameRegex = new("^(All settings|Ratings)$") }).ClickAsync(); // up on a phone, a tab elsewhere
        await Expect(LeaveQuestion(page)).ToBeVisibleAsync();
        await look(page, "the question before leaving");
        await Button(LeaveQuestion(page), "Leave without saving").ClickAsync();
        await OpenAsync2("/settings/ratings");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Ratings");
        await Expect(page.Locator(".rated").First).ToBeVisibleAsync();
        await look(page, "the page of the ratings");
        await App.Services.GetRequiredService<ITasteRepository>().SaveDescriptionAsync(TasteDescription.Create("Only proofs. " + LongWord, "An older default.", App.Time.GetUtcNow()), Ct);
        await OpenAsync2("/settings/system");
        await Button(page, "Read it").ClickAsync();
        await look(page, "the settings with a changed default");
        await Button(page, "Back to the default…").ClickAsync();
        await Expect(Dialog(page)).ToBeVisibleAsync();
        await look(page, "the question before going back to the default");
        await Button(Dialog(page), "Cancel").ClickAsync();
        await OpenAsync2("/settings/ratings");
        await Button(page, "Forget all ratings…").ClickAsync();
        await Expect(Dialog(page)).ToBeVisibleAsync();
        await look(page, "the question before forgetting all ratings");
        await Button(Dialog(page), "Cancel").ClickAsync();
        await page.GetByText("Correct or remove").First.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Your rating");
        await look(page, "one rating");
        await Button(page, "Remove this rating").ClickAsync();
        await Expect(Dialog(page)).ToBeVisibleAsync();
        await look(page, "the question before removing a rating");
        await OpenAsync2("/taste/ratings/nothing");
        await Expect(Text(page, "There is no such rating")).ToBeVisibleAsync();
        await look(page, "no such rating");

        // The check
        App.Llm.JudgesBy = _ => new VerdictOutput("Because.", "watch", [], true);
        await OpenAsync2("/taste/check");
        await Expect(Button(page, "Start")).ToBeVisibleAsync();
        await look(page, "a check that can be started");
        App.Llm.ReturnsVerdictAfter(_check, "watch", "Slow.");
        await Button(page, "Start").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Progressbar)).ToBeVisibleAsync();
        await look(page, "a check that runs");
        await Button(page, "Stop").ClickAsync();
        await Expect(Text(page, "The last check was stopped")).ToBeVisibleAsync();
        await look(page, "a check that was stopped");
        _check.Set();
        await Button(page, "Start").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Table)).ToBeVisibleAsync();
        await Button(page, "Details").ClickAsync();
        await look(page, "the result of a check");

        // The library with everything in it
        App.Captions.For("wwwwwwwwwww", () =>
        {
            _captions.Wait(TimeSpan.FromSeconds(120), CancellationToken.None);
            return Captions("Waits");
        });
        var waiting = await Api.SubmitLinkAsync("https://youtu.be/wwwwwwwwwww", Ct).ItemIdAsync();
        await OpenAsync2("/items/" + waiting);
        await Expect(Text(page, "Reading the captions…")).ToBeVisibleAsync();
        await look(page, "a video that is being worked on");
        await OpenAsync2("/");
        await Expect(Rows(page).First).ToBeVisibleAsync();
        await OpenAsync2("/?added=" + waiting);
        await Expect(page.Locator(".add-said")).ToHaveTextAsync("Added. Its gist is being made.");
        await look(page, "the library after a video was shared");
        await AddAsync(page, "not a link");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("That doesn't look like a YouTube video link.");
        await look(page, "the library with all kinds of items and a link that is none");

        // No connection
        Func<IRoute, Task> abort = route => route.AbortAsync();
        await page.RouteAsync("**/api/v1/events", abort);
        await OpenAsync2("/items/" + full);
        await Expect(page.GetByRole(AriaRole.Banner).GetByText("No connection. Trying again…")).ToBeVisibleAsync(new() { Timeout = 15_000 });
        await look(page, "a gist without a connection");
    }

    /// <summary>
    /// The search of spec 009: open with nothing set, its tags, everything set, both lists, only similar ones, nothing, and no answer.
    /// </summary>
    private static async Task WalkSearchAsync(IPage page, Func<string, Task> openAsync, Func<string, Task> look)
    {
        var search = page.GetByRole(AriaRole.Search, new() { Name = "Search your gists" });
        var field = search.GetByRole(AriaRole.Textbox, new() { Name = "Search your gists" });
        ILocator Tag(string start) => search.Locator($"[data-tag^='{start}']");

        await openAsync("/");
        await Expect(Rows(page).First).ToBeVisibleAsync();
        await Expect(field).ToBeVisibleAsync();
        await Button(search, "Filters").ClickAsync();
        await Expect(Tag("pendulum")).ToBeVisibleAsync();
        await look("the open filters");

        await field.FillAsync("pendulum");
        await Expect(Rows(page).Locator(".row-why mark").First).ToBeVisibleAsync(); // with the answer, the list goes to its start on a phone
        await Button(search, "Skim").ClickAsync();
        await Tag("pendulum").ClickAsync();
        await Tag("awordwithout").ClickAsync();
        await Expect(search.GetByRole(AriaRole.List, new() { Name = "Chosen filters" }).GetByRole(AriaRole.Button)).ToHaveCountAsync(2);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Rows(page).Locator(".row-why mark")).ToHaveTextAsync("pendulum");
        await look("a search with everything set and a row that says why it was found");
        await Button(search, "Filters").ClickAsync();
        await Expect(Button(search, "Remove the verdict Skim")).ToBeVisibleAsync();
        await look("a search with everything set and closed filters");

        await Button(search, "Clear").ClickAsync();
        await field.FillAsync("clock");
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Show \\d+ with a similar spelling") }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Similar spelling" })).ToBeVisibleAsync();
        await look("what fits exactly, and what is spelt similarly");

        await field.FillAsync("clcok");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Nothing fits exactly. Similar spelling:" })).ToBeVisibleAsync();
        await look("only what is spelt similarly");
        await field.FillAsync(LongWord + " zeppelin");
        await Expect(page.GetByText("No gist fits this search.").First).ToBeVisibleAsync();
        await Expect(Button(page, "Clear the search")).ToBeVisibleAsync();
        await look("a search that finds nothing");

        Func<IRoute, Task> refuse = route => route.FulfillAsync(new() { Status = 500, Body = "{}" });
        await page.RouteAsync("**/api/v1/*/search", refuse);
        await field.FillAsync("bread");
        await Expect(page.GetByText("The search did not work.")).ToBeVisibleAsync(new() { Timeout = 15_000 });
        await look("a search that did not work");
        await page.UnrouteAsync("**/api/v1/*/search", refuse);

        await Button(search, "Clear").ClickAsync(); // it would stay in this tab
        await Expect(Rows(page).Nth(5)).ToBeVisibleAsync();
    }

    /// <summary>
    /// The player of spec 006: it plays, is paused, waits for a press, and cannot play. With spec 007: only the marked points, of which there are
    /// two, the last one of them, the whole video instead, and the transcript with a way back of its own.
    /// </summary>
    private async Task WalkPlayerAsync(IPage page, string id, Func<Task> openAsync, Func<string, Task> look)
    {
        var time = Gist(page).Locator(".moments").First.Locator(".time").First;
        var current = Gist(page).Locator(".moment[aria-current]");

        await openAsync();
        await time.ClickAsync();
        await Expect(current).ToContainTextAsync("Now playing");
        await look("a gist whose video plays");
        await UntilAsync(async () => (await Api.GetItemAsync(id, Ct)).Watched, "the video counted as watched");

        await StandIn.DoAsync(page, "pause()");
        await Expect(current).ToContainTextAsync("Paused");
        await OpenSuggestionAsync(page);
        await OpenAboutAsync(page);
        await page.EvaluateAsync("(document.documentElement.dataset.layout === 'phone' ? document.scrollingElement : document.querySelector('.gist-column')).scrollTop = 1e6");
        await Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Back to now") })).ToBeVisibleAsync();
        await look("a gist whose video is paused, with the way back to where it is");

        var chosen = page.GetByRole(AriaRole.Group, new() { Name = "What plays" }).Locator("[aria-pressed=true]");
        await openAsync();
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Play the 2 marked points") }).ClickAsync();
        await Expect(chosen).ToHaveAccessibleNameAsync("Marked point 1 of 2");
        await Expect(current).ToContainTextAsync("Now playing");
        await look("a gist whose marked points play");
        await Button(page, "Next marked point").ClickAsync();
        await Expect(chosen).ToHaveAccessibleNameAsync("Marked point 2 of 2");
        await Expect(current).ToContainTextAsync("Now playing");
        await StandIn.DoAsync(page, "pause()");
        await Expect(current).ToContainTextAsync("Paused");
        await look("the last marked point, paused");
        await Button(page, "Whole video").ClickAsync();
        await Expect(chosen).ToHaveAccessibleNameAsync("Whole video");
        await look("the whole video of a gist with marked points");
        var transcript = page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Transcript") });
        if (await transcript.CountAsync() > 0)
        {
            await transcript.ClickAsync(); // on a phone it is a part of the gist
        }

        await Expect(page.Locator(".transcript li[aria-current=true]")).ToHaveCountAsync(1);
        await page.EvaluateAsync("(document.documentElement.dataset.layout === 'phone' ? document.scrollingElement : document.querySelector('.transcript-column')).scrollTop = 1e6");
        await Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Back to now") })).ToBeVisibleAsync();
        await look("a transcript with the way back to the line that is spoken");

        Player!.Block = "told";
        await openAsync();
        await time.ClickAsync();
        await Expect(page.GetByText("Press play in the player.")).ToBeVisibleAsync();
        await look("a player that needs a press");
        await openAsync();
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Play the 2 marked points") }).ClickAsync();
        await Expect(page.GetByText("Press play in the player.")).ToBeVisibleAsync();
        await look("a player that needs a press for the marked points");
        Player.Block = null;

        Player.Refuses("fullfullful");
        await openAsync();
        await time.ClickAsync();
        await Expect(page.GetByText("YouTube does not play this video here.")).ToBeVisibleAsync();
        await look("a video that YouTube does not play here");
        await Button(page, "Close player").ClickAsync();
        await Expect(Button(page, "Play video")).ToHaveCountAsync(0);
        await look("the picture of a video that YouTube does not play here");
        Player.Allows("fullfullful");

        await openAsync();
        await time.ClickAsync();
        await Expect(current).ToContainTextAsync("Now playing");
        await StandIn.DoAsync(page, "fail(5)");
        await Expect(page.GetByText("The video could not be played.")).ToBeVisibleAsync();
        await look("a player that failed");
        await openAsync();
    }

    /// <summary>What only a tablet has: a gist beside the strip, and the list that opens over it, without and with a search.</summary>
    protected async Task WalkStripAsync(string engine, Func<IPage, string, Task> look)
    {
        StartApp();
        var id = await SeedAsync();
        var page = await OpenAsync(engine, Screens.Tablet, "/items/" + id);
        await Expect(SuggestionButton(page)).ToBeVisibleAsync();
        await look(page, "a gist beside the strip");
        await Button(page, "Show the list").ClickAsync();
        await Expect(Dialog(page).Locator(".row").First).ToBeVisibleAsync();
        await look(page, "the opened strip");

        await page.GotoAsync("/");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Search your gists" }).FillAsync("pendulum");
        await Expect(Rows(page).Locator(".row-why mark").First).ToBeVisibleAsync();
        await page.GotoAsync("/items/" + id);
        await Expect(page.Locator(".strip-button")).ToHaveAccessibleNameAsync(new Regex("^Show the list, \\d+ gists? found"));
        await look(page, "a strip with what was found");
        await page.Locator(".strip-button").ClickAsync();
        await Expect(Dialog(page).Locator(".row").First).ToBeVisibleAsync();
        await look(page, "the opened strip with a search");
    }

    /// <summary>The pages of the server, and what is only there on a protected copy.</summary>
    protected async Task WalkProtectedAsync(string engine, Screen screen, Func<IPage, string, Task> look)
    {
        Expected.AddRange(["401", "403", "404", "429", "Failed to load"]);
        App.WithFormsSignIn();
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "A gist", additions: [], cancellationToken: Ct);
        await App.Services.GetRequiredService<RatingService>().RateAsync(id, new RatingInput(Verdict.Watch, [], null, null, null), Ct);
        var context = await NewContextAsync(engine, screen.Options(engine));
        var page = await context.NewPageAsync();

        async Task SignInAsync(string password)
        {
            await page.GetByLabel("Username").FillAsync(FormsCopy.Username);
            await page.GetByLabel("Password").FillAsync(password);
            await Button(page, "Sign in").ClickAsync();
        }

        await page.GotoAsync("/items/" + id);
        await Expect(Button(page, "Sign in")).ToBeVisibleAsync();
        await look(page, "the sign-in");
        await SignInAsync("wrong");
        await Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await look(page, "the sign-in after a mistake");
        await SignInAsync(FormsCopy.Password);
        await Expect(Button(page, "Sign out")).ToBeVisibleAsync();
        await look(page, "a gist on a protected copy");

        await OpenSettingsGroupAsync(page, "System");
        await Description(page).FillAsync("Half a thought");
        await context.ClearCookiesAsync();
        await Button(page, "Save").ClickAsync();
        await Expect(page.GetByText("You have been signed out.")).ToBeVisibleAsync();
        await page.EvaluateAsync("document.scrollingElement.scrollTo(0, 1e6)"); // to the end, where the notice covers nothing
        await look(page, "an ended session with words that are not saved");

        page = await context.NewPageAsync();
        foreach (var address in new[] { "/signed-out", "/access-denied", "/auth-error" })
        {
            await page.GotoAsync(address);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();
            await look(page, address);
        }

        await page.GotoAsync("/login");
        var blocked = page.GetByText("Too many attempts.");
        for (var i = 0; i < 6 && !await blocked.IsVisibleAsync(); i++)
        {
            await SignInAsync("wrong");
            await Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        }

        await Expect(blocked).ToBeVisibleAsync();
        await look(page, "the sign-in after too many attempts");
    }

    /// <summary>All kinds of items. Returns the one whose gist has everything that a gist can have.</summary>
    private async Task<string> SeedAsync()
    {
        await App.SeedDoneItemsAsync(20, cancellationToken: Ct);
        await App.SeedGistAsync("skipskipski", "Bread without kneading: what time does that hands do not, explained over a whole afternoon", "Slow Kitchen", 1312, [], "skip", closeCall: true, cancellationToken: Ct);
        await App.SeedGistAsync("watchwatchw", LongWord, LongWord, 36_000, [], cancellationToken: Ct);
        await App.SeedGistAsync("nothingnoth", "Neither suggested nor rated", verdict: null, tags: ["baking"], cancellationToken: Ct);
        await App.SeedGistAsync("towertowert", "A tower with a clokc", tags: [], cancellationToken: Ct); // mistyped, for the search
        var deleted = await App.SeedGistAsync("deleteddele", "Deleted, and its rating kept", additions: [], cancellationToken: Ct);
        await Api.RateAsync(deleted, "skip", Ct);
        await Api.DeleteGistAsync(deleted, Ct);
        return await App.SeedGistAsync(
            "fullfullful",
            "How a mechanical clock keeps time, and why it still loses some",
            "The Bench",
            3725,
            [new(100, "The escapement in slow motion", AdditionKind.Substance), new(300, "A word from the sponsor", AdditionKind.Filler)],
            "skim",
            "Two parts show what words cannot.",
            marks: ["K2", "A1"],
            missing: [new TimeRange(500, 600)],
            captionLanguage: "de",
            captionKind: TranscriptKind.AutoGenerated,
            captionLines: 120,
            tags: ["pendulum clocks", LongWord.ToLowerInvariant()[..30], "escapements", "timekeeping", "history of technology"],
            cancellationToken: Ct);
    }
}
