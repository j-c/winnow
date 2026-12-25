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

    private static Task PressedAsync(IPage page, string name, bool pressed = true) =>
        Expect(Button(Gist(page), name)).ToHaveAttributeAsync("aria-pressed", pressed ? "true" : "false");

    [Theory]
    [EveryEngine]
    public async Task US1_S5_One_tap_agrees_and_one_corrects_and_reasons_and_the_watched_mark_take_one_each(string engine)
    {
        var page = await OpenGistAsync(engine);
        await Expect(Gist(page).GetByRole(AriaRole.Group, new() { Name = "Your verdict" }).GetByRole(AriaRole.Button)).ToHaveTextAsync(["Agree", "Should be Watch", "Should be Skim"]);

        await Button(Gist(page), "Agree").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skip");
        await PressedAsync(page, "Skip");
        Assert.Equal("skip", (await RatingAsync())!.Verdict);

        await Button(Gist(page), "Watch").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Watch");
        await Expect(Suggestion(page)).ToContainTextAsync("Suggestion: Skip"); // what Winnow had said stays readable
        await PressedAsync(page, "Skip", pressed: false);

        // Two reasons in quick succession: both have to arrive.
        await Button(Gist(page), "Needed the detail").ClickAsync();
        await Button(Gist(page), "The gist was enough").ClickAsync();
        await PressedAsync(page, "Needed the detail");
        await PressedAsync(page, "The gist was enough");
        await Button(Gist(page), "I watched it").ClickAsync();
        await PressedAsync(page, "I watched it");

        var rating = (await RatingAsync())!;
        Assert.Equal(("watch", true), (rating.Verdict, rating.Watched));
        Assert.Equal(["gist_was_enough", "needed_the_detail"], rating.Reasons.Order());
        await Button(Gist(page), "Needed the detail").ClickAsync();
        await PressedAsync(page, "Needed the detail", pressed: false);
        await Button(Gist(page), "I watched it").ClickAsync();
        await PressedAsync(page, "I watched it", pressed: false);
        Assert.Equal((1, false), ((await RatingAsync())!.Reasons.Count, (await RatingAsync())!.Watched));

        await AssertNotReloadedAsync(page);
        await AssertNoSidewaysScrollingAsync(page);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{_id}");
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S5_Words_are_saved_with_a_button_and_removing_the_rating_takes_all_of_it_back(string engine)
    {
        var page = await OpenGistAsync(engine);
        await Expect(Gist(page).GetByLabel("In your own words")).ToHaveCountAsync(0); // it comes with a verdict
        await Button(Gist(page), "Should be Skim").ClickAsync();
        var words = Gist(page).GetByLabel("In your own words");
        await Expect(words).ToHaveAttributeAsync("maxlength", "500");

        await words.PressSequentiallyAsync("One part is good.");
        await Expect(Gist(page)).ToContainTextAsync("Not saved yet");
        Assert.Null((await RatingAsync())!.Words);
        await Button(Gist(page), "Save").ClickAsync();
        await Expect(Gist(page).GetByText("Saved", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(("skim", "One part is good."), ((await RatingAsync())!.Verdict, (await RatingAsync())!.Words));

        await page.ReloadAsync();
        await Expect(words).ToHaveValueAsync("One part is good.");
        await PressedAsync(page, "Skim");

        await Button(Gist(page), "Remove my rating").ClickAsync();
        await Expect(Button(Gist(page), "Agree")).ToBeVisibleAsync();
        await Expect(words).ToHaveCountAsync(0);
        await Expect(Suggestion(page)).Not.ToContainTextAsync("You:");
        Assert.Null(await RatingAsync());
    }

    [Theory]
    [EveryEngine]
    public async Task The_library_shows_the_verdict_of_the_owner_after_a_rating(string engine)
    {
        var page = await OpenGistAsync(engine, closeCall: true);
        await Expect(Suggestion(page)).ToContainTextAsync("Close call");

        await Button(Gist(page), "Should be Watch").ClickAsync();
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
        await Expect(Gist(page).GetByRole(AriaRole.Group, new() { Name = "Your verdict" }).GetByRole(AriaRole.Button)).ToHaveTextAsync(["Watch", "Skim", "Skip"]);

        await Button(Gist(page), "Skim").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("You: Skim");
        App.Llm.ReturnsVerdict("watch", "The new reason.");
        await Button(Gist(page), "Try again").ClickAsync();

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
            await Button(Gist(page), "Agree").ClickAsync();
            await Expect(Suggestion(page)).ToContainTextAsync("You: Skip");
        }

        App.Llm.ReturnsVerdictAfter(_gate, "watch", "The new reason.");
        await Button(Gist(page), "Suggest again").ClickAsync();
        await Expect(Suggestion(page)).ToContainTextAsync("Making a new suggestion…");
        await Expect(Suggestion(page)).ToContainTextAsync("The old reason.");
        await Expect(Button(Gist(page), "Suggest again")).ToHaveAttributeAsync("aria-disabled", "true");

        _gate.Set();
        await Expect(Suggestion(page)).ToContainTextAsync("The new reason.");
        await Expect(Suggestion(page)).ToContainTextAsync("Suggestion: Watch");
        await Expect(Suggestion(page)).Not.ToContainTextAsync("Making a new suggestion…");
        await Expect(Button(Gist(page), "Suggest again")).ToHaveAttributeAsync("aria-disabled", "false");
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task A_new_suggestion_that_fails_leaves_the_old_one_and_offers_another_try(string engine)
    {
        var page = await OpenGistAsync(engine);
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
    public async Task US1_S3_A_time_opens_the_video_there_beside_Winnow_and_marks_it_as_watched(string engine, string place, string moment)
    {
        var page = await OpenGistAsync(engine);
        await Button(Gist(page), "Agree").ClickAsync();
        await PressedAsync(page, "I watched it", pressed: false);

        var video = await page.Context.RunAndWaitForPageAsync(() => TimeAsync(page, place, link => link.ClickAsync()));

        await video.WaitForURLAsync($"https://www.youtube.com/watch?v={Video}{moment}");
        Assert.True(await video.EvaluateAsync<bool>("window.opener === null"), "YouTube's page has a hold on Winnow's.");
        await PressedAsync(page, "I watched it");
        Assert.True((await RatingAsync())!.Watched);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{_id}");
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine("middle button")]
    [EveryEngine("keyboard")]
    public async Task US1_S3_The_middle_button_and_the_keyboard_mark_the_video_as_well(string engine, string with)
    {
        var page = await OpenGistAsync(engine);

        await TimeAsync(page, "Second point", with == "keyboard" ? link => link.PressAsync("Enter") : link => link.ClickAsync(new() { Button = MouseButton.Middle }));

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

        await act(page.GetByRole(AriaRole.Listitem).Filter(new() { HasTextRegex = new Regex(Regex.Escape(place) + @"(?!\d)") }).GetByRole(AriaRole.Link).First);
    }
}
