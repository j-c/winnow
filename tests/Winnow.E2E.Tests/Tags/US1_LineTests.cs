using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Llm;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Tags;

/// <summary>Spec 005 US1: the verdict and the tags in one line right under the title, and what opening it shows.</summary>
public sealed class US1_LineTests : TagsTest
{
    private readonly ManualResetEventSlim _gate = new(false);

    public override async ValueTask DisposeAsync()
    {
        _gate.Set();
        await base.DisposeAsync();
        _gate.Dispose();
    }

    private static Regex Exactly(string text) => new($@"^\s*{Regex.Escape(text).Replace(@"\ ", @"\s*", StringComparison.Ordinal)}\s*$");

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S2_The_verdict_and_the_tags_stand_right_under_the_title_and_above_everything_else(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedAsync(["rye", "bread"], closeCall: true));

        await ShowsAsync(page, ["rye", "bread"], 0);
        string[] order = [".gist-head h1", ".gist-head p", ".suggestion", .. screen == Screens.Phone ? [".gist .video-box"] : Array.Empty<string>(), ".tldr", ".moments"];
        var tops = new List<float>();
        foreach (var part in order)
        {
            tops.Add((await PlacesAsync(page, part))[0][1]);
        }

        Assert.Equal(tops.Order(), tops);
        Assert.Equal(screen == Screens.Phone ? 1 : 0, await page.Locator(".gist .video-box").CountAsync());

        // From left to right: the verdict, that it was a close call, and the tags. In one row, but on a phone the font of the system decides
        // whether the last one still fits.
        await Expect(Line(page)).ToHaveTextAsync(Exactly("Suggestion: Skip Close call rye bread"));
        var places = await PlacesAsync(page);
        Assert.Equal(4, places.Length);
        Assert.InRange(Rows(places), 1, screen == Screens.Phone ? 2 : 1);
        var firstRow = Rows(places) == 1 ? places : places[..3];
        Assert.Equal(1, Rows(firstRow));
        Assert.Equal(firstRow.Select(p => p[0]).Order(), firstRow.Select(p => p[0]));
        await Expect(Suggestion(page)).Not.ToContainTextAsync("Best for");
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone, 3)]
    [EveryEngine(Screens.Tablet, 3)]
    [EveryEngine(Screens.Laptop, 4)]
    [EveryEngine(Screens.Wide, 5)]
    public async Task US1_S3_The_closed_line_shows_the_first_tags_and_counts_the_others(string engine, string screen, int shown)
    {
        var page = await OpenGistAsync(engine, screen, await SeedAsync());

        await ShowsAsync(page, Five[..shown], 5 - shown);
        if (shown < 5)
        {
            await Expect(Tags(page).GetByText($"+{5 - shown}", new() { Exact = true })).ToBeVisibleAsync();
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S4_A_tap_anywhere_on_the_line_opens_it_also_on_a_tag_and_a_second_one_closes_it(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedAsync());
        await Expect(SuggestionButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Suggestion(page)).Not.ToContainTextAsync("The reason.");

        await Tags(page).GetByText("sourdough").ClickAsync(new() { Force = true }); // the area of the button lies over it

        await Expect(SuggestionButton(page)).ToHaveAttributeAsync("aria-expanded", "true");
        await ShowsAsync(page, Five, 0);
        await Expect(Suggestion(page)).ToHaveTextAsync(new Regex(
            @"^\s*Suggestion: Skip\s*rye\s*sourdough\s*bread\s*ovens\s*baking\s*Best for: People who bake\.\s*The reason\.\s*Your verdict\s*Watch\s*Skim\s*Skip\s*Selected by Winnow"));

        await Line(page).Locator(".pill").ClickAsync(new() { Force = true });

        await Expect(SuggestionButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Suggestion(page)).Not.ToContainTextAsync("Best for");
        await Expect(Tags(page).GetByRole(AriaRole.Listitem).First).ToHaveTextAsync("rye");
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S5_Rating_changes_the_verdict_in_the_line_and_moves_nothing_while_it_is_saved(string engine, string screen)
    {
        var id = await SeedAsync();
        var page = await OpenGistAsync(engine, screen, id);
        await OpenSuggestionAsync(page);
        await ShowsAsync(page, Five, 0);
        var before = await PlacesAsync(page);
        var height = (await Line(page).BoundingBoxAsync())!.Height;
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/api/v1/items/*/rating", async route =>
        {
            await held.Task;
            await route.ContinueAsync();
        });
        var saving = Suggestion(page).GetByRole(AriaRole.Status);

        await Button(Suggestion(page), "Watch").ClickAsync();
        await Expect(saving).ToHaveTextAsync("Saving…");
        await SameAsync();
        held.SetResult();
        await Expect(saving).ToHaveTextAsync("Saved");
        await Expect(Line(page)).ToContainTextAsync("You: Watch");
        await SameAsync();
        await Button(Suggestion(page), "Skim").ClickAsync();
        await Expect(Line(page)).ToContainTextAsync("You: Skim");
        await SameAsync();

        // It is said beside the heading of the buttons, and not in the line.
        await Expect(Line(page)).Not.ToContainTextAsync("Sav");
        var heading = (await Suggestion(page).GetByRole(AriaRole.Heading, new() { Name = "Your verdict" }).BoundingBoxAsync())!;
        var buttons = (await Button(Suggestion(page), "Watch").BoundingBoxAsync())!;
        Assert.InRange((await saving.BoundingBoxAsync())!.Y, heading.Y - 10, buttons.Y);

        async Task SameAsync()
        {
            Assert.Equal(before, await PlacesAsync(page));
            Assert.Equal(height, (await Line(page).BoundingBoxAsync())!.Height);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task Without_tags_there_is_the_verdict_alone_and_without_a_verdict_there_are_the_tags(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedAsync([]));
        await Expect(Line(page)).ToHaveTextAsync(Exactly("Suggestion: Skip"));
        await Expect(Tags(page)).ToHaveCountAsync(0);
        Assert.Single(await PlacesAsync(page));

        var other = await App.SeedGistAsync("bbbbbbbbbbb", "Another", tags: ["rye"], verdict: null, cancellationToken: Ct);
        page = await OpenGistAsync(engine, Screens.Phone, other);
        await Expect(Line(page)).ToHaveTextAsync(Exactly("No verdict yet rye"));
    }

    [Theory]
    [EveryEngine]
    public async Task A_suggestion_that_is_made_again_or_failed_is_told_right_under_the_closed_line(string engine)
    {
        var id = await SeedAsync(["rye"]);
        App.Llm.ReturnsVerdictAfter(_gate, "watch", "Slow.").FailsVerdict(LlmErrorKind.InvalidOutput);
        var page = await OpenGistAsync(engine, Screens.Phone, id);

        await Api.SuggestAgainAsync(id, Ct);
        await UnderTheLineAsync("Making a new suggestion…");
        _gate.Set();
        await Expect(Line(page)).ToContainTextAsync("Suggestion: Watch");
        await Api.SuggestAgainAsync(id, Ct);
        await UnderTheLineAsync("Winnow could not make a new suggestion.");
        await Expect(Button(Suggestion(page), "Try again")).ToBeVisibleAsync();

        async Task UnderTheLineAsync(string message)
        {
            var note = Suggestion(page).Locator(".suggestion-line + *");
            await Expect(note).ToContainTextAsync(message);
            await Expect(note).ToBeVisibleAsync();
            await Expect(SuggestionButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
            await ShowsAsync(page, ["rye"], 0);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task An_item_without_a_gist_has_no_line_and_its_picture_follows_the_title(string engine)
    {
        Expected.Add("ailed");
        App.Captions.For(Video, () =>
        {
            _gate.Wait(TimeSpan.FromSeconds(30));
            return Core.Abstractions.CaptionResult.Failed(Core.Items.FailureCode.NoCaptions, "No captions are available for this video.");
        });
        StartApp();
        var id = await Api.SubmitLinkAsync("https://youtu.be/" + Video, Ct).ItemIdAsync();
        var page = await OpenGistAsync(engine, Screens.Phone, id);
        await Expect(Gist(page)).ToContainTextAsync("Reading the captions…");
        await NoLineAsync();

        _gate.Set();
        await Expect(Gist(page)).ToContainTextAsync("No captions are available for this video.");
        await NoLineAsync();

        async Task NoLineAsync()
        {
            await Expect(Suggestion(page)).ToHaveCountAsync(0);
            await Expect(page.Locator(".gist-head + .video-box")).ToBeVisibleAsync();
        }
    }

    [Theory]
    [EveryEngine]
    public async Task A_screen_reader_gets_the_verdict_the_list_of_tags_and_how_many_more_there_are(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Phone, await SeedAsync());
        await ShowsAsync(page, Five[..3], 2);

        await Expect(Suggestion(page)).ToMatchAriaSnapshotAsync("""
            - region "Suggestion":
              - text: "Suggestion:"
              - strong: Skip
              - list "Tags":
                - listitem: rye
                - listitem: sourdough
                - listitem: bread
                - listitem: 2 more tags
              - button "Why, or change the verdict"
            """);
        await Expect(Suggestion(page)).Not.ToContainTextAsync("ovens"); // what is not shown is not read
        await Expect(SuggestionButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Tags(page).Locator("a, button")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task A_tag_does_not_look_like_the_verdict_or_like_a_button(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedAsync());
        const string Look = "e => { const s = getComputedStyle(e); return [s.borderTopColor, s.fontWeight, s.textDecorationLine, s.fontSize, s.cursor, s.borderTopLeftRadius].join(' ') }";

        var tag = (await Tags(page).GetByRole(AriaRole.Listitem).First.EvaluateAsync<string>(Look)).Replace("rgba(0, 0, 0, 0)", "none", StringComparison.Ordinal);
        Assert.Matches(@"^none 400 none 13px auto [1-6]px$", tag);
        Assert.DoesNotContain("rgba(0, 0, 0, 0)", await Tags(page).GetByRole(AriaRole.Listitem).First.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
        Assert.Matches(@"^rgb.* 600 none 14px", await Line(page).Locator(".pill").EvaluateAsync<string>(Look));
    }
}
