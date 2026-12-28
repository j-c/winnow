using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.Core.Llm;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US1 on a phone: say what the suggestion should have been, open the video, and ask for a new suggestion.</summary>
public sealed class US1_RateTests : InterfaceTest
{
    private const string Video = "aaaaaaaaaaa";
    private readonly ManualResetEventSlim _gate = new(false);
    private string _id = string.Empty;

    public override async ValueTask DisposeAsync()
    {
        _gate.Set();
        await base.DisposeAsync();
        _gate.Dispose();
    }

    private async Task<IPage> OpenGistAsync(string engine, string? verdict = "skip", bool closeCall = false)
    {
        StartApp();
        _id = await App.SeedGistAsync(
            Video, additions: [new(100, "The demonstration", AdditionKind.Substance)], verdict: verdict, reason: "The old reason.", closeCall: closeCall, cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Phone, $"/items/{_id}");
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();
        await MarkPageAsync(page);
        return page;
    }

    private async Task<Winnow.Web.Api.Contracts.Rating?> RatingAsync() => (await Api.GetItemAsync(_id, Ct)).Gist!.Rating;

    private static ILocator Suggestion(IPage page) => Gist(page).GetByRole(AriaRole.Region, new() { Name = "Suggestion" });

    private static ILocator Verdicts(IPage page) => Gist(page).GetByRole(AriaRole.Group, new() { Name = "Verdict", Exact = true }).GetByRole(AriaRole.Button);

    private static Task PressedAsync(IPage page, string name, bool pressed = true) =>
        Expect(Button(Gist(page), name)).ToHaveAttributeAsync("aria-pressed", pressed ? "true" : "false");

    /// <summary>What the panel says about saving. It stands beside the heading of the buttons, where it moves nothing.</summary>
    private static ILocator Saving(IPage page) => Suggestion(page).GetByRole(AriaRole.Status);

    [Theory]
    [EveryEngine]
    public async Task The_suggestion_is_one_verdict_until_its_reason_and_the_others_are_asked_for(string engine)
    {
        var page = await OpenGistAsync(engine);
        await Expect(Suggestion(page)).ToHaveTextAsync(new Regex("^\\s*Suggestion: Skip\\s*$"));
        Assert.InRange((await Suggestion(page).GetByText("Suggestion:").BoundingBoxAsync())!.Width, 0, 1); // only for screen readers

        await SuggestionButton(page).ClickAsync();
        await Expect(SuggestionButton(page)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Suggestion(page)).ToContainTextAsync("Best for: Seed readers.");
        await Expect(Suggestion(page)).ToContainTextAsync("The old reason.");
        await Expect(Suggestion(page)).Not.ToContainTextAsync("Winnow suggests"); // the verdict above is Winnow's already
        await Expect(Verdicts(page)).ToHaveCountAsync(3);
        await Expect(Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Clear") })).ToHaveCountAsync(0); // nothing to clear yet
        await Expect(Suggestion(page).Locator("textarea, input")).ToHaveCountAsync(0);

        // The owner's verdict takes the place of Winnow's, whose reason then says what it is for.
        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Watch");
        Assert.InRange((await Suggestion(page).GetByText("You:").BoundingBoxAsync())!.Width, 0, 1);
        await Expect(Suggestion(page)).Not.ToContainTextAsync("Suggestion:");
        await Expect(Suggestion(page)).ToContainTextAsync("Winnow suggests Skip: The old reason.");

        // The whole line closes it, not only the chevron.
        await Suggestion(page).Locator(".pill").ClickAsync(new() { Force = true }); // the area of the button lies over it
        await Expect(SuggestionButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Verdicts(page)).ToHaveCountAsync(0);
        await Expect(Suggestion(page)).ToHaveTextAsync(new Regex("^\\s*You: Watch\\s*$"));
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S5_One_tap_agrees_and_one_corrects_and_reasons_take_one_each(string engine)
    {
        var page = await OpenGistAsync(engine);
        await OpenSuggestionAsync(page);
        await Expect(Verdicts(page)).ToHaveTextAsync(["Watch", "Skim", "Skip"]);
        await PressedAsync(page, "Skip"); // what Winnow suggests
        await PressedAsync(page, "Watch", pressed: false);
        Assert.Null(await RatingAsync());

        await Button(Gist(page), "Skip").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skip");
        await PressedAsync(page, "Skip");
        Assert.Equal("skip", (await RatingAsync())!.Verdict);

        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Watch");
        await PressedAsync(page, "Skip", pressed: false);

        // Two reasons in quick succession: both have to arrive.
        await Button(Gist(page), "Needed the detail").ClickAsync();
        await Button(Gist(page), "The gist was enough").ClickAsync();
        await PressedAsync(page, "Needed the detail");
        await PressedAsync(page, "The gist was enough");

        var rating = (await RatingAsync())!;
        Assert.Equal("watch", rating.Verdict);
        Assert.Equal(["gist_was_enough", "needed_the_detail"], rating.Reasons.Order());
        await Button(Gist(page), "Needed the detail").ClickAsync();
        await PressedAsync(page, "Needed the detail", pressed: false);
        Assert.Equal(["gist_was_enough"], (await RatingAsync())!.Reasons);

        await AssertNotReloadedAsync(page);
        await AssertNoSidewaysScrollingAsync(page);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{_id}");
    }

    [Theory]
    [EveryEngine]
    public async Task A_tap_says_that_it_is_saved_only_when_the_server_has_taken_it(string engine)
    {
        Expected.AddRange(["Failed to load resource", "due to access control checks", "ERR_FAILED"]);
        var page = await OpenGistAsync(engine);
        await OpenSuggestionAsync(page);
        await Expect(Saving(page)).ToBeEmptyAsync();
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/api/v1/items/*/rating", async route =>
        {
            await held.Task;
            await route.ContinueAsync();
        });
        var height = (await Suggestion(page).Locator(".suggestion-line").BoundingBoxAsync())!.Height;

        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Saving(page)).ToHaveTextAsync("Saving…");
        Assert.Null(await RatingAsync());
        held.SetResult();
        await Expect(Saving(page)).ToHaveTextAsync("Saved");
        Assert.Equal("watch", (await RatingAsync())!.Verdict);
        Assert.Equal(height, (await Suggestion(page).Locator(".suggestion-line").BoundingBoxAsync())!.Height);
        await Expect(Saving(page)).ToBeEmptyAsync(new() { Timeout = 10_000 }); // it is news only for a moment

        await Button(Gist(page), "Needed the detail").ClickAsync();
        await Expect(Saving(page)).ToHaveTextAsync("Saved");
        Assert.Equal(["needed_the_detail"], (await RatingAsync())!.Reasons);

        await page.UnrouteAllAsync();
        await page.RouteAsync("**/api/v1/items/*/rating", route => route.AbortAsync());
        await Button(Gist(page), "Skim").ClickAsync();
        await Expect(Suggestion(page).GetByRole(AriaRole.Alert)).ToContainTextAsync("Not saved.");
        await Expect(Saving(page)).ToBeEmptyAsync();
        await PressedAsync(page, "Watch");

        await page.UnrouteAllAsync();
        await Button(Suggestion(page), "Try again").ClickAsync();
        await Expect(Saving(page)).ToHaveTextAsync("Saved");
        await Expect(Suggestion(page).GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        Assert.Equal("skim", (await RatingAsync())!.Verdict);
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S5_Clearing_takes_all_of_the_rating_back(string engine)
    {
        var page = await OpenGistAsync(engine);
        await OpenSuggestionAsync(page);
        await Button(Gist(page), "Skim").ClickAsync();
        await Button(Gist(page), "Not my interest").ClickAsync();
        await PressedAsync(page, "Not my interest");
        await page.ReloadAsync();
        await OpenSuggestionAsync(page);
        await PressedAsync(page, "Skim");
        await PressedAsync(page, "Not my interest");

        await Button(Gist(page), "Clear (back to Skip)").ClickAsync();
        await PressedAsync(page, "Skip");
        await PressedAsync(page, "Skim", pressed: false);
        await Expect(Button(Gist(page), "Skip")).ToBeFocusedAsync(); // the button that was pressed is gone
        await Expect(Button(Gist(page), "Not my interest")).ToHaveCountAsync(0);
        await Expect(Suggestion(page)).Not.ToContainTextAsync("You:");
        await Expect(Suggestion(page)).ToContainTextAsync("Suggestion: Skip");
        await Expect(Saving(page)).ToHaveTextAsync("Saved");
        Assert.Null(await RatingAsync());
    }

    /// <summary>They can only be written on the page of the rating, and nobody sees them here.</summary>
    [Theory]
    [EveryEngine]
    public async Task A_tap_leaves_the_words_that_were_saved_with_the_rating(string engine)
    {
        var page = await OpenGistAsync(engine);
        await Api.RateAsync(_id, "skim", Ct, words: "One part is good.");
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skim");

        await OpenSuggestionAsync(page);
        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Watch");

        Assert.Equal(("watch", "One part is good."), ((await RatingAsync())!.Verdict, (await RatingAsync())!.Words));
    }

    [Theory]
    [EveryEngine]
    public async Task The_library_shows_the_verdict_of_the_owner_after_a_rating(string engine)
    {
        var page = await OpenGistAsync(engine, closeCall: true);
        await Expect(Suggestion(page)).ToContainTextAsync("Close call");

        await OpenSuggestionAsync(page);
        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Watch");
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Library" }).ClickAsync();

        await Expect(Rows(page).First).ToContainTextAsync("You: Watch");
        await Expect(Rows(page).First).Not.ToContainTextAsync("Suggestion:");
        await Expect(Rows(page).First).Not.ToContainTextAsync("Close call");
    }

    [Theory]
    [EveryEngine]
    public async Task A_gist_without_a_suggestion_says_so_and_can_be_rated_and_get_one(string engine)
    {
        var page = await OpenGistAsync(engine, verdict: null);
        await Expect(Suggestion(page)).ToContainTextAsync("Winnow could not make a suggestion.");
        await OpenSuggestionAsync(page);
        await Expect(Verdicts(page)).ToHaveTextAsync(["Watch", "Skim", "Skip"]);
        await Expect(Gist(page).Locator(".rating [aria-pressed=true]")).ToHaveCountAsync(0);

        await Button(Gist(page), "Skim").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skim");
        App.Llm.ReturnsVerdict("watch", "The new reason.");
        await Button(Gist(page), "Try again").ClickAsync();

        await OpenSuggestionAsync(page);
        await Expect(Suggestion(page)).ToContainTextAsync("The new reason.");
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skim");
    }

    [Theory]
    [EveryEngine(false)]
    [EveryEngine(true)]
    public async Task US1_S6_The_old_suggestion_stays_readable_until_the_new_one_takes_its_place(string engine, bool rated)
    {
        var page = await OpenGistAsync(engine);
        if (rated)
        {
            await OpenSuggestionAsync(page);
            await Button(Gist(page), "Skip").ClickAsync();
            await Expect(Suggestion(page)).ToContainTextAsync("You: Skip");
        }

        await OpenSuggestionAsync(page);
        App.Llm.ReturnsVerdictAfter(_gate, "watch", "The new reason.");
        await Button(Gist(page), "Suggest again").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("Making a new suggestion…");
        await Expect(Suggestion(page)).ToContainTextAsync("The old reason.");
        await Expect(Button(Gist(page), "Suggest again")).ToHaveAttributeAsync("aria-disabled", "true");

        _gate.Set();
        await Expect(Suggestion(page)).ToContainTextAsync("The new reason.");
        await Expect(Suggestion(page)).ToContainTextAsync(rated ? "Winnow suggests Watch: The new reason." : "Suggestion: Watch");
        await Expect(Suggestion(page)).Not.ToContainTextAsync("Making a new suggestion…");
        await Expect(Button(Gist(page), "Suggest again")).ToHaveAttributeAsync("aria-disabled", "false");
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task A_new_suggestion_that_fails_leaves_the_old_one_and_offers_another_try(string engine)
    {
        var page = await OpenGistAsync(engine);
        await OpenSuggestionAsync(page);
        App.Llm.FailsVerdict(LlmErrorKind.InvalidOutput, times: 1);

        await Button(Gist(page), "Suggest again").ClickAsync();
        await UntilAsync(
            async () =>
            {
                App.Time.Advance(TimeSpan.FromMinutes(2)); // Winnow's own pauses between tries
                return (await Api.GetItemAsync(_id, Ct)).Gist!.SuggestionState == "failed";
            },
            "the suggestion failed");

        await Expect(Suggestion(page)).ToContainTextAsync("Winnow could not make a new suggestion.");
        await Expect(Suggestion(page)).ToContainTextAsync("The old reason.");
        App.Llm.ReturnsVerdict("watch", "The new reason.");
        await Button(Suggestion(page), "Try again").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("The new reason.");
        await Expect(Suggestion(page)).Not.ToContainTextAsync("could not make");
    }

    [Theory]
    [EveryEngine("Watch on YouTube", "")]
    [EveryEngine("Second point", "&t=200s")]
    [EveryEngine("The demonstration", "&t=100s")]
    [EveryEngine("seeded sentence number 4", "&t=40s")]
    public async Task US1_S3_The_video_opens_there_beside_Winnow_and_is_marked_as_watched(string engine, string place, string moment)
    {
        var page = await OpenGistAsync(engine);
        await Api.RateAsync(_id, "skip", Ct);
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skip");
        Assert.False((await RatingAsync())!.Watched);

        var video = await page.Context.RunAndWaitForPageAsync(() => TimeAsync(page, place, link => link.ClickAsync(place == "Watch on YouTube" ? new() : new() { Button = MouseButton.Middle })));

        await video.WaitForURLAsync($"https://www.youtube.com/watch?v={Video}{moment}");
        Assert.True(await video.EvaluateAsync<bool>("window.opener === null"), "YouTube's page has a hold on Winnow's.");
        await UntilAsync(async () => (await RatingAsync())!.Watched, "the video was marked as watched");
        await Expect(page).ToHaveURLAsync($"{Address}/items/{_id}");
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine("middle button")]
    [EveryEngine("keyboard")]
    public async Task US1_S3_The_middle_button_and_the_keyboard_mark_the_video_as_well(string engine, string with)
    {
        var page = await OpenGistAsync(engine);

        await TimeAsync(page, "Watch on YouTube", with == "keyboard" ? link => link.PressAsync("Enter") : link => link.ClickAsync(new() { Button = MouseButton.Middle }));

        await UntilAsync(async () => (await Api.GetItemAsync(_id, Ct)).Watched, "the video was marked as watched");
        Assert.Null(await RatingAsync()); // it is no rating by itself
        await Expect(page).ToHaveURLAsync($"{Address}/items/{_id}");
    }

    /// <summary>Does something with the link to the video in the entry that has this text.</summary>
    private static async Task TimeAsync(IPage page, string place, Func<ILocator, Task> act)
    {
        if (place == "Watch on YouTube")
        {
            await act(Gist(page).GetByRole(AriaRole.Link, new() { Name = place }));
            return;
        }

        if (place.StartsWith("seeded", StringComparison.Ordinal))
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Transcript") }).ClickAsync();
        }
        else if (place == "The demonstration")
        {
            await OpenAboutAsync(page); // what watching adds is in there
        }

        await act(page.GetByRole(AriaRole.Listitem).Filter(new() { HasTextRegex = new Regex(Regex.Escape(place) + @"(?!\d)") }).GetByRole(AriaRole.Link).First);
    }
}
