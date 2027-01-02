using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US5: the taste in the settings, the page of the ratings (spec 010, FR-006) and the page of one rating.</summary>
public sealed class US5_TasteTests : InterfaceTest
{
    private static ILocator Text(IPage page) => page.GetByLabel("What is worth your time?");

    private static ILocator Ratings(IPage page) => page.Locator(".rated");

    private static ILocator Saved(IPage page) => page.GetByRole(AriaRole.Main).GetByText("Saved", new() { Exact = true });

    private static ILocator Dialog(IPage page) => page.GetByRole(AriaRole.Dialog);

    /// <summary>Rated gists, the newest last. The gist of the newest is deleted.</summary>
    private async Task<List<string>> SeedRatingsAsync(int count)
    {
        StartApp();
        List<string> ids = [];
        for (var i = 1; i <= count; i++)
        {
            ids.Add(await App.SeedGistAsync($"video{i:D6}", $"Video number {i:D2} with a rather long title that needs two lines on a phone", additions: [], cancellationToken: Ct));
            await Api.RateAsync(ids[^1], "skip", Ct, reasons: ["gist_was_enough", "not_my_interest"], words: i % 2 == 0 ? "AWordWithoutAnySpacesThatIsWiderThanTheWholeScreenOfAPhone" : "Half of it.");
            App.Time.Advance(TimeSpan.FromSeconds(1));
        }

        await Api.DeleteGistAsync(ids[^1], Ct);
        return ids;
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S1_The_taste_has_the_description_the_number_of_ratings_the_check_and_the_export(string engine, string screen)
    {
        await SeedRatingsAsync(3);
        var page = await OpenAsync(engine, screen);
        await OpenSettingsGroupAsync(page, "Your taste");

        await Expect(page).ToHaveTitleAsync("W · Your taste");
        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync(
            ["In your words", "Your ratings", "Does it help?", "Take it with you"]);
        await Expect(Text(page)).ToHaveValueAsync(TasteText.Default);
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("This is the description that comes with Winnow.");
        await Expect(Button(page, "Back to the default…")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("What you said about 3 gists.");
        await Expect(Ratings(page)).ToHaveCountAsync(0); // they have a page of their own
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "See your ratings" })).ToHaveAttributeAsync("href", "/taste/ratings");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Check", Exact = true })).ToHaveAttributeAsync("href", "/taste/check");
        await Expect(Button(page, "Export")).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task FR006_The_ratings_have_a_page_of_their_own_that_the_taste_leads_to_and_back(string engine, string screen)
    {
        await SeedRatingsAsync(3);
        var page = await OpenAsync(engine, screen);
        await OpenSettingsGroupAsync(page, "Your taste");
        await page.GetByRole(AriaRole.Link, new() { Name = "See your ratings" }).ClickAsync();

        await Expect(page).ToHaveTitleAsync("W · Your ratings");
        await Expect(page).ToHaveURLAsync(Address + "/taste/ratings");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Your ratings");
        await Expect(Ratings(page)).ToHaveCountAsync(3);
        await Expect(Ratings(page).Nth(0)).ToContainTextAsync("Video number 03"); // the newest first
        await Expect(Ratings(page).Nth(0)).ToContainTextAsync("gist deleted");
        await Expect(Ratings(page).Nth(1)).ToContainTextAsync("You: Skip");
        await Expect(Ratings(page).Nth(1)).ToContainTextAsync("Winnow had suggested: Watch");
        await Expect(Ratings(page).Nth(1)).ToContainTextAsync("The gist was enough · Not my interest");
        await Expect(Ratings(page).Nth(1)).ToContainTextAsync("AWordWithoutAnySpaces");
        await Expect(Button(page, "Forget all ratings…")).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Back to your taste" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S2_The_description_is_saved_or_a_message_says_why_not(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen, "/settings/taste");
        await Expect(Text(page)).ToHaveValueAsync(TasteText.Default);

        await Text(page).FillAsync("  ");
        await Button(page, "Save").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("Not saved. An empty description says nothing about what is worth your time.");
        await Expect(Text(page)).ToHaveValueAsync("  ");

        var tooLong = new string('a', TasteText.MaxLength + 1);
        await Text(page).FillAsync(tooLong);
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("Not saved yet");
        await Button(page, "Save").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("Not saved. That is too long: at most 4,000 characters.");
        await Expect(Text(page)).ToHaveValueAsync(tooLong);
        Assert.True((await Api.GetDescriptionAsync(Ct)).IsDefault);

        await Text(page).FillAsync("Only proofs.\nAnd ideas.");
        await Button(page, "Save").ClickAsync();
        await Expect(Saved(page)).ToBeVisibleAsync();
        Assert.Equal("Only proofs.\nAnd ideas.", (await Api.GetDescriptionAsync(Ct)).Text);
        await page.ReloadAsync();
        await Expect(Text(page)).ToHaveValueAsync("Only proofs.\nAnd ideas.");
    }

    [Theory]
    [EveryEngine]
    public async Task An_answer_that_was_on_its_way_does_not_undo_a_saved_description(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/settings/taste");
        await Expect(Text(page)).ToHaveValueAsync(TasteText.Default);
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var late = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/api/v1/taste/description", async route =>
        {
            if (route.Request.Method != "GET")
            {
                await route.ContinueAsync();
                return;
            }

            var answer = await route.FetchAsync();
            asked.TrySetResult();
            await late.Task;
            await route.FulfillAsync(new() { Response = answer });
            answered.TrySetResult();
        });
        await TurnAsync(page, hidden: true);
        await TurnAsync(page, hidden: false); // connects anew and reads what is shown once more
        await asked.Task.WaitAsync(Ct);

        await Text(page).FillAsync("Only proofs.");
        await Button(page, "Save").ClickAsync();
        await Expect(Saved(page)).ToBeVisibleAsync();
        late.SetResult();
        await answered.Task.WaitAsync(Ct);
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");

        await Expect(Text(page)).ToHaveValueAsync("Only proofs.");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S3_A_changed_default_can_be_read_and_going_back_to_it_shows_it_and_asks(string engine, string screen)
    {
        StartApp();
        var repository = App.Services.GetRequiredService<ITasteRepository>();
        await repository.SaveDescriptionAsync(TasteDescription.Create("Only proofs.", "An older default.", App.Time.GetUtcNow()), Ct);
        var page = await OpenAsync(engine, screen, "/settings/taste");
        await Expect(page.GetByText("The description that comes with Winnow has changed since you wrote yours.")).ToBeVisibleAsync();
        await Button(page, "Read it").ClickAsync();
        await Expect(page.Locator(".note .as-written")).ToHaveTextAsync(TasteText.Default);

        await Text(page).ClickAsync();
        await page.Keyboard.TypeAsync("More: ");
        await Button(page, "Back to the default…").ClickAsync();
        await Expect(Dialog(page)).ToContainTextAsync("Go back to the default description?");
        await Expect(Dialog(page).Locator(".as-written")).ToHaveTextAsync(TasteText.Default);
        await Button(Dialog(page), "Cancel").ClickAsync();
        await Expect(Text(page)).ToHaveValueAsync(new Regex("More: "));

        await Button(page, "Back to the default…").ClickAsync();
        await Button(Dialog(page), "Use the default").ClickAsync();
        await Expect(Dialog(page)).ToHaveCountAsync(0); // and nobody asks about what was typed
        await Expect(Text(page)).ToHaveValueAsync(TasteText.Default);
        Assert.True((await Api.GetDescriptionAsync(Ct)).IsDefault);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S4_Older_ratings_follow_and_each_leads_to_its_gist_or_video_and_to_its_correction(string engine, string screen)
    {
        var ids = await SeedRatingsAsync(45);
        await Api.SetWatchedAsync(ids[8], true, Ct);
        var page = await OpenAsync(engine, screen, "/taste/ratings");
        await MarkPageAsync(page);
        await Expect(Ratings(page).First).ToContainTextAsync("Video number 45");
        await Ratings(page).Last.ScrollIntoViewIfNeededAsync();
        await Expect(Ratings(page)).ToHaveCountAsync(40);
        await Ratings(page).Last.ScrollIntoViewIfNeededAsync();
        await Expect(Ratings(page)).ToHaveCountAsync(45);
        Assert.Equal(45, (await Ratings(page).AllTextContentsAsync()).Select(t => Regex.Match(t, "Video number [0-9]+").Value).Distinct().Count());
        await Expect(Ratings(page).First.GetByRole(AriaRole.Link).First).ToHaveAttributeAsync("href", new Regex("youtube.com/watch\\?v=video000045"));

        // The rating of a gist far down
        var row = Ratings(page).Filter(new() { HasText = "Video number 09" });
        await Expect(row.GetByRole(AriaRole.Link).First).ToHaveAttributeAsync("href", $"/items/{ids[8]}");
        // Read with it in the middle, below others: the page is kept with the rating at the top of the screen, and the corrected one becomes the
        // newest, so only one that is not at the top stays where it was.
        await row.EvaluateAsync("async e => { e.scrollIntoView({ block: 'center' }); for (let i = 0; i < 10; i++) await new Promise(done => requestAnimationFrame(done)) }");
        await row.GetByText("Correct or remove").ClickAsync();
        await Expect(page).ToHaveTitleAsync("W · Your rating");
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("TL;DR of Video number 09");
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("Winnow had suggested: Watch — ");
        await AssertNoSidewaysScrollingAsync(page);
        await Button(page, "Skim").ClickAsync();
        await Button(page, "Not my interest").ClickAsync(); // both are saved with the tap
        await Expect(Button(page, "Not my interest")).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(Saved(page)).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Main).Locator("textarea, input")).ToHaveCountAsync(0);
        await Expect(Button(page, "Save")).ToHaveCountAsync(0);
        var rating = (await Api.GetItemAsync(ids[8], Ct)).Gist!.Rating!;
        Assert.Equal(("skim", "Half of it.", true), (rating.Verdict, rating.Words, rating.Watched)); // what is not shown stays
        Assert.Equal(["gist_was_enough"], rating.Reasons);

        // Back at the same place, with the new rating
        await page.GetByRole(AriaRole.Link, new() { Name = "Back to your ratings" }).ClickAsync();
        await Expect(Ratings(page).Filter(new() { HasText = "Video number 08" })).ToBeInViewportAsync();
        await Expect(Ratings(page).First).ToContainTextAsync("Video number 09"); // a corrected rating is the newest one again
        await Expect(row).ToContainTextAsync("You: Skim");
        await Expect(row).ToContainTextAsync("Half of it.");
        await Expect(Ratings(page)).ToHaveCountAsync(45);
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S4_The_rating_of_a_deleted_gist_is_removed_after_a_question(string engine, string screen)
    {
        Expected.Add("404");
        await SeedRatingsAsync(2);
        var page = await OpenAsync(engine, screen, "/taste/ratings");
        await Ratings(page).First.GetByText("Correct or remove").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("You deleted this gist and kept your rating.");
        var address = page.Url;

        await Button(page, "Remove this rating").ClickAsync();
        await Expect(Dialog(page)).ToContainTextAsync("Everything that was kept with it is deleted too");
        await Button(Dialog(page), "Cancel").ClickAsync();
        Assert.Equal(2, (await Api.GetRatingsAsync(Ct)).Total);

        await Button(page, "Remove this rating").ClickAsync();
        await Button(Dialog(page), "Remove").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/taste/ratings");
        await Expect(Dialog(page)).ToHaveCountAsync(0);
        await Expect(Ratings(page)).ToHaveCountAsync(1);
        Assert.Equal(1, (await Api.GetRatingsAsync(Ct)).Total);

        await page.GotoAsync(address);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("There is no such rating");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S5_Forgetting_all_ratings_says_how_many_and_asks(string engine, string screen)
    {
        var ids = await SeedRatingsAsync(25);
        var page = await OpenAsync(engine, screen);
        await Expect(Rows(page).First).ToContainTextAsync("You: Skip");
        await OpenSettingsGroupAsync(page, "Your taste");
        await page.GetByRole(AriaRole.Link, new() { Name = "See your ratings" }).ClickAsync();
        await page.Locator(".library-end:visible").ScrollIntoViewIfNeededAsync();
        await Expect(page.Locator(".rated")).ToHaveCountAsync(25); // while older ones come, the button below them still moves

        await Button(page, "Forget all ratings…").ClickAsync();
        await Expect(Dialog(page)).ToContainTextAsync("Forget all 25 ratings?");
        await Expect(Button(Dialog(page), "Cancel")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(Dialog(page)).ToHaveCountAsync(0);
        Assert.Equal(25, (await Api.GetRatingsAsync(Ct)).Total);

        await Button(page, "Forget all ratings…").ClickAsync();
        await Button(Dialog(page), "Forget them").ClickAsync();
        await Expect(page.GetByText("None yet. Agree with a suggestion on a gist, or say what it should have been.")).ToBeVisibleAsync();
        Assert.Equal(0, (await Api.GetRatingsAsync(Ct)).Total);
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Winnow" }).ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(ids.Count - 1);
        await Expect(Rows(page).First).ToContainTextAsync("Suggestion: Watch");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S7_The_export_is_the_file_of_the_api(string engine, string screen)
    {
        await SeedRatingsAsync(3);
        var page = await OpenAsync(engine, screen, "/settings/taste");

        var download = await page.RunAndWaitForDownloadAsync(() => Button(page, "Export").ClickAsync());

        Assert.StartsWith("winnow-taste-", download.SuggestedFilename, StringComparison.Ordinal);
        var file = await File.ReadAllTextAsync((await download.PathAsync())!, Ct);
        Assert.Equal(await Api.GetStringAsync("/api/v1/taste/export", Ct), file);
        Assert.Equal(3, JsonDocument.Parse(file).RootElement.GetProperty("ratings").GetArrayLength());
        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");
    }

    [Theory]
    [EveryEngine]
    public async Task The_export_of_an_ended_session_leads_to_the_sign_in(string engine)
    {
        var page = await OpenSettingsOfEndedSessionAsync(engine);

        await Button(page, "Export").ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/login\\?returnUrl="));
    }

    [Theory]
    [EveryEngine]
    public async Task FR025b_Text_that_is_not_saved_is_asked_about(string engine)
    {
        StartApp();
        var page = await OpenAsync(engine, Screens.Laptop, "/settings/taste");
        var home = page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Winnow" });

        await Text(page).ClickAsync();
        await page.Keyboard.TypeAsync("More: ");
        await home.ClickAsync();
        await Button(LeaveQuestion(page), "Stay").ClickAsync();
        await Expect(Text(page)).ToHaveValueAsync(new Regex("More: "));
        await home.ClickAsync();
        await Button(LeaveQuestion(page), "Leave without saving").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/");
        await page.EvaluateAsync("history.back()");
        await Expect(Text(page)).ToHaveValueAsync(TasteText.Default);
        Assert.True((await Api.GetDescriptionAsync(Ct)).IsDefault);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task A_correction_says_that_it_is_saved_or_why_not_also_when_the_gist_is_deleted(string engine, string screen)
    {
        Expected.AddRange(["Failed to load resource", "due to access control checks", "ERR_FAILED"]);
        await SeedRatingsAsync(2);
        var page = await OpenAsync(engine, screen, "/taste/ratings");
        await Ratings(page).First.GetByText("Correct or remove").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("You deleted this gist and kept your rating.");
        await Expect(Button(page, "Skip")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Clear") })).ToHaveCountAsync(0); // removing asks first

        // Two taps in quick succession: both have to arrive.
        await Button(page, "Watch").ClickAsync();
        await Button(page, "Needed the detail").ClickAsync();
        await Expect(Saved(page)).ToBeVisibleAsync();
        var rating = (await Api.GetRatingsAsync(Ct)).Ratings[0];
        Assert.Equal("watch", rating.Verdict);
        Assert.Equal(["gist_was_enough", "needed_the_detail", "not_my_interest"], rating.Reasons.Order());

        await page.RouteAsync("**/api/v1/taste/ratings/*", route => route.Request.Method == "GET" ? route.ContinueAsync() : route.AbortAsync());
        await Button(page, "Skim").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Not saved. Winnow cannot be reached.");
        await Expect(Saved(page)).ToHaveCountAsync(0);
        await Expect(Button(page, "Watch")).ToHaveAttributeAsync("aria-pressed", "true");

        await page.UnrouteAllAsync();
        await Button(page, "Try again").ClickAsync();
        await Expect(Saved(page)).ToBeVisibleAsync();
        await Expect(Button(page, "Skim")).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.Equal("skim", (await Api.GetRatingsAsync(Ct)).Ratings[0].Verdict);

        await page.GetByRole(AriaRole.Link, new() { Name = "Back to your ratings" }).ClickAsync(); // nothing is asked, for nothing is unsaved
        await Expect(page).ToHaveURLAsync(Address + "/taste/ratings");
        await Expect(Ratings(page).First).ToContainTextAsync("You: Skim");
        await AssertNoSidewaysScrollingAsync(page);
    }
}
