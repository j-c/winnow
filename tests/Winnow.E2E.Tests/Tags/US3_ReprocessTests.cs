using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Tags;

/// <summary>Spec 005 US3: "Reprocess" in the menu of a gist, and what is seen until the new one is there.</summary>
public sealed class US3_ReprocessTests : TagsTest
{
    private const string Waiting = "Making this gist again… You can go on reading this one.";
    private readonly ManualResetEventSlim _gate = new(false);

    public override async ValueTask DisposeAsync()
    {
        _gate.Set();
        await base.DisposeAsync();
        _gate.Dispose();
    }

    private static ILocator Head(IPage page) => Gist(page).Locator(".gist-head");

    /// <summary>What the head says while nothing is made again, and nothing went wrong.</summary>
    private static readonly Regex Quiet = new(@"^\s*Rye at home\s*The Bakery · 10:00\s*$");

    private void ScriptNew(string tldr = "How rye dough behaves.") => App.Llm.Returns(new GistOutput(
        tldr, [new("Point one", 0, null), new("Point two", 200, null), new("Point three", 400, null)], "People with an oven.", [new(100, "The dough on the scales", "substance")]))
        .ReturnsVerdict("watch", "The new reason.").ReturnsTagsAfter(_gate, "rye bread", "baking");

    /// <summary>Keeps every polite message, also one that is gone by the time a test looks.</summary>
    private static Task CollectMessagesAsync(IPage page) => page.EvaluateAsync(
        """
        () => {
          window.said = []
          const place = document.querySelector('[role=status].visually-hidden')
          new MutationObserver(() => place.textContent.trim() && window.said.push(place.textContent.trim())).observe(place, { childList: true, characterData: true, subtree: true })
        }
        """);

    private static Task<string[]> SaidAsync(IPage page) => page.EvaluateAsync<string[]>("window.said");

    /// <summary>All tries, with the pauses between them on the app's clock.</summary>
    private Task FailForGoodAgainAsync(string id) => UntilAsync(
        async () =>
        {
            App.Time.Advance(TimeSpan.FromMinutes(2));
            return (await Api.GetItemAsync(id, Ct)).Gist!.ReprocessState == "failed";
        },
        "the reprocessing failed");

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US3_S1_A_gist_without_tags_shows_its_verdict_alone_and_can_be_made_again(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedAsync([]));

        await Expect(Line(page)).ToHaveTextAsync(new Regex(@"^\s*Suggestion: Skip\s*$"));
        Assert.Single(await PlacesAsync(page));
        await Expect(Suggestion(page)).Not.ToContainTextAsync("tag");
        await Expect(Head(page)).ToHaveTextAsync(Quiet);
        await CanBeChosenAsync(page, "Reprocess", true);
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US3_S2_and_S3_The_old_gist_stays_until_the_new_one_takes_its_place_with_all_that_was_unfolded(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedAsync([]));
        await OpenSuggestionAsync(page);
        await OpenAboutAsync(page);
        await CollectMessagesAsync(page);
        ScriptNew();

        await ChooseAsync(page, "Reprocess");

        await Expect(Head(page)).ToContainTextAsync(Waiting);
        await Expect(Dots(page)).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Expect(Messages(page)).ToHaveTextAsync("Making this gist again.");
        await Expect(Gist(page)).ToContainTextAsync("TL;DR of Rye at home.");
        await Expect(Suggestion(page)).ToContainTextAsync("The reason.");

        // Pressing what cannot be pressed asks for nothing.
        var asked = new List<string>();
        page.Request += (_, request) => asked.Add(request.Method + " " + new Uri(request.Url).AbsolutePath);
        await Dots(page).ClickAsync();
        foreach (var name in new[] { "Reprocess", "Suggest again" })
        {
            await Expect(Choice(page, name)).ToHaveAttributeAsync("aria-disabled", "true");
            await Choice(page, name).ClickAsync(new() { Force = true });
        }

        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        Assert.DoesNotContain(asked, a => a.StartsWith("POST", StringComparison.Ordinal));
        await page.Keyboard.PressAsync("Escape");
        await Expect(Dots(page)).ToBeFocusedAsync();

        _gate.Set();
        await Expect(Gist(page)).ToContainTextAsync("How rye dough behaves.");
        await ShowsAsync(page, ["rye bread", "baking"], 0);
        await Expect(Line(page)).ToContainTextAsync("Suggestion: Watch");
        await Expect(Suggestion(page)).ToContainTextAsync("Best for: People with an oven.");
        await Expect(Suggestion(page)).ToContainTextAsync("The new reason.");
        await Expect(About(page).Locator(".fold-content")).ToBeVisibleAsync();
        await Expect(Head(page)).ToHaveTextAsync(Quiet);
        await Expect(Dots(page)).ToBeFocusedAsync();
        await Expect(Messages(page)).ToHaveTextAsync("The new gist is there.");
        Assert.Equal(["Making this gist again.", "The new gist is there."], await SaidAsync(page));
        await CanBeChosenAsync(page, "Reprocess", true);
        await CanBeChosenAsync(page, "Suggest again", true);
        await AssertNotReloadedAsync(page);
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US3_S4_The_rating_stays_and_so_does_the_place_in_the_list(string engine, string screen)
    {
        StartApp();
        await App.SeedGistAsync("bbbbbbbbbbb", "An older one", cancellationToken: Ct);
        var id = await SeedAsync([]);
        await App.SeedGistAsync("ccccccccccc", "A newer one", cancellationToken: Ct);
        await Api.RateAsync(id, "skim", Ct);
        await Api.SetWatchedAsync(id, true, Ct);
        App.Time.Advance(TimeSpan.FromDays(1));
        var page = await OpenGistAsync(engine, screen, id);
        ScriptNew();
        _gate.Set();

        await ChooseAsync(page, "Reprocess");

        await Expect(Gist(page)).ToContainTextAsync("How rye dough behaves.");
        await Expect(Line(page)).ToContainTextAsync("You: Skim");
        if (screen == Screens.Phone)
        {
            await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Library" }).ClickAsync();
        }

        await Expect(Rows(page)).ToHaveTextAsync([new Regex("A newer one"), new Regex("Rye at home.*You: Skim", RegexOptions.Singleline), new Regex("An older one")]);
        Assert.True((await Api.GetLibraryAsync(Ct))[1].Watched);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US3_S5_When_it_fails_the_old_gist_is_there_with_the_reason_and_another_try(string engine, string screen)
    {
        var id = await SeedAsync(["rye"]);
        var page = await OpenGistAsync(engine, screen, id);
        await CollectMessagesAsync(page);
        App.Llm.Fails(LlmErrorKind.Unavailable).Fails(LlmErrorKind.Unavailable).Fails(LlmErrorKind.Unavailable);

        await ChooseAsync(page, "Reprocess");
        await Expect(Head(page)).ToContainTextAsync(Waiting);
        await Expect(Messages(page)).ToHaveTextAsync("Making this gist again.");
        await FailForGoodAgainAsync(id);

        await Expect(Head(page)).ToContainTextAsync("This gist could not be made again. " + FailureMessages.For(FailureCode.ProviderUnavailable));
        await Expect(Gist(page)).ToContainTextAsync("TL;DR of Rye at home.");
        await ShowsAsync(page, ["rye"], 0);
        await Expect(Messages(page)).ToHaveTextAsync("The gist could not be made again.");
        Assert.Equal(["Making this gist again.", "The gist could not be made again."], await SaidAsync(page));
        await AssertNoSidewaysScrollingAsync(page);

        ScriptNew();
        _gate.Set();
        await Button(Head(page), "Try again").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Dots(page)).ToBeFocusedAsync(); // that button is gone
        await Expect(Gist(page)).ToContainTextAsync("How rye dough behaves.");
        await Expect(Head(page)).ToHaveTextAsync(Quiet);
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task When_asking_does_not_get_through_it_says_so_and_can_be_pressed_again(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());
        Expected.Add("ailed");
        Expected.Add("/api/v1/");
        await page.RouteAsync("**/api/v1/items/*/reprocess", route => route.AbortAsync());

        await ChooseAsync(page, "Reprocess");
        await Expect(Head(page).GetByRole(AriaRole.Alert)).ToHaveTextAsync("Not started. Winnow cannot be reached.");

        await page.UnrouteAllAsync();
        ScriptNew();
        _gate.Set();
        await ChooseAsync(page, "Reprocess");
        await Expect(Gist(page)).ToContainTextAsync("How rye dough behaves.");
        await Expect(Head(page).GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task A_suggestion_that_failed_before_cannot_be_tried_again_while_the_gist_is_made_again(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync(verdict: null));
        var again = Button(Suggestion(page), "Try again");
        await Expect(again).ToHaveAttributeAsync("aria-disabled", "false");
        ScriptNew();

        await ChooseAsync(page, "Reprocess");
        await Expect(again).ToHaveAttributeAsync("aria-disabled", "true");

        _gate.Set();
        await Expect(Line(page)).ToContainTextAsync("Suggestion: Watch");
        await Expect(again).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task What_is_being_read_stays_in_its_place_when_a_longer_gist_comes(string engine, string screen)
    {
        // What is worth jumping to stands below the key point that is read, and makes the page long enough.
        string[] marks = [.. Enumerable.Range(1, 12).Select(i => $"A{i}")];
        StartApp();
        var id = await App.SeedGistAsync(
            Video, "Rye at home", additions: [.. Enumerable.Range(1, 12).Select(i => new Addition(400 + (i * 15), $"Something to see, number {i}", AdditionKind.Substance))],
            verdict: "skim", marks: marks, captionLines: 300, cancellationToken: Ct);
        var page = await OpenGistAsync(engine, screen, id);
        await page.SetViewportSizeAsync(page.ViewportSize!.Width, 600);
        var point = Gist(page).Locator(".moments").First.Locator(".moment").Nth(2);
        await ReadAsync(point, -12);
        App.Llm.Returns(new GistOutput(
            string.Join(' ', Enumerable.Repeat("How rye dough behaves when it is left alone for a night.", 12)),
            [new("Point one", 0, null), new(string.Join(' ', Enumerable.Repeat("Point two is longer now.", 30)), 200, null), new("Point three", 400, null)],
            "People with an oven.",
            [.. Enumerable.Range(1, 12).Select(i => new AdditionOutput(400 + (i * 15), $"Another thing to see, number {i}", "substance"))]))
            .ReturnsVerdict("skim", "Another reason.", false, marks);

        await Api.ReprocessAsync(id, Ct);

        await Expect(point).ToContainTextAsync("Point three");
        await StaysAsync(point, -12);
        await AssertNotReloadedAsync(page);
    }
}
