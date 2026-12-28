using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US2: the list beside the open gist. Both always say the same (FR-026), and choosing never moves the list (FR-012).</summary>
public sealed class US2_ListBesideGistTests : InterfaceTest
{
    private readonly ManualResetEventSlim _gate = new(false);

    public override async ValueTask DisposeAsync()
    {
        _gate.Set();
        await base.DisposeAsync();
        _gate.Dispose();
    }

    private static ILocator List(IPage page) => page.Locator(".list-column");

    private static ILocator Row(IPage page, string title) => Rows(page).Filter(new() { HasText = title });

    private static ILocator Title(IPage page) => Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 });

    private async Task<List<string>> SeedGistsAsync(int count)
    {
        StartApp();
        List<string> ids = [];
        for (var i = 1; i <= count; i++)
        {
            ids.Add(await App.SeedGistAsync($"video{i:D6}", $"Gist number {i:D2}", additions: [], cancellationToken: Ct));
        }

        return ids;
    }

    [Theory]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US2_S1_Choosing_changes_everything_of_the_gist_and_leaves_the_list_where_it_is(string engine, string screen)
    {
        var ids = await SeedGistsAsync(30);
        var page = await OpenAsync(engine, screen, $"/items/{ids[^1]}");
        await Expect(Title(page)).ToHaveTextAsync("Gist number 30");
        await Expect(Row(page, "Gist number 30").GetByRole(AriaRole.Link)).ToHaveAttributeAsync("aria-current", "page");
        await MarkPageAsync(page);
        await page.SetViewportSizeAsync(page.ViewportSize!.Width, 600); // so that all columns scroll
        await Gist(page).EvaluateAsync("e => { e.scrollTop = 300; }");
        await page.Locator(".transcript-column").EvaluateAsync("e => { e.scrollTop = 300; }");
        await Row(page, "Gist number 12").ScrollIntoViewIfNeededAsync();

        var place = await ClickInAsync(List(page), Row(page, "Gist number 12").GetByRole(AriaRole.Link));

        Assert.True(place > 500, "The list was not scrolled.");

        await Expect(page).ToHaveURLAsync($"{Address}/items/{ids[11]}");
        await Expect(Title(page)).ToHaveTextAsync("Gist number 12");
        await Expect(page).ToHaveTitleAsync("Gist number 12 · Winnow");
        await Expect(Gist(page)).ToContainTextAsync("TL;DR of Gist number 12.");
        await Expect(page.Locator(".video-column").GetByRole(AriaRole.Link, new() { Name = "Watch on YouTube" })).ToHaveAttributeAsync("href", new Regex("video000012$"));
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(60);
        Assert.Equal((0, 0), (await ScrolledAsync(Gist(page)), await ScrolledAsync(page.Locator(".transcript-column"))));

        await Expect(List(page).Locator("[aria-current]")).ToHaveCountAsync(1);
        await Expect(Row(page, "Gist number 12").GetByRole(AriaRole.Link)).ToHaveAttributeAsync("aria-current", "page");
        Assert.Equal(place, await ScrolledAsync(List(page)));
        Assert.Single(page.Context.Pages);
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S4_Rating_and_a_new_suggestion_show_in_the_list_at_once(string engine)
    {
        await SeedGistsAsync(1);
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "The open one", additions: [], verdict: "skip", closeCall: true, cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        var row = Row(page, "The open one");
        await Expect(row).ToContainTextAsync("Suggestion: Skip");
        await Expect(row).ToContainTextAsync("Close call");

        App.Llm.ReturnsVerdict("watch", "The new reason.");
        await Button(Gist(page), "Suggest again").ClickAsync();
        await Expect(row).ToContainTextAsync("Suggestion: Watch");
        await Expect(row).Not.ToContainTextAsync("Close call");
        await OpenSuggestionAsync(page);
        await Expect(Gist(page)).ToContainTextAsync("The new reason.");

        await Button(Gist(page), "Skim").ClickAsync();
        await Expect(Gist(page)).ToContainTextAsync("You: Skim");
        await Expect(row).ToContainTextAsync("You: Skim", new() { Timeout = 100 });
        await Button(Gist(page), "Clear (back to Watch)").ClickAsync();
        await Expect(Gist(page)).Not.ToContainTextAsync("You:");
        await Expect(row).ToContainTextAsync("Suggestion: Watch", new() { Timeout = 100 });
    }

    [Theory]
    [EveryEngine(true)]
    [EveryEngine(false)]
    public async Task US2_S4_A_retry_shows_in_both_wherever_it_was_asked_for(string engine, bool inTheList)
    {
        var healthy = false;
        App.Captions.For("aaaaaaaaaaa", () =>
        {
            if (!Volatile.Read(ref healthy))
            {
                return CaptionResult.Failed(FailureCode.ProviderUnavailable, "The language model service could not be reached.");
            }

            _gate.Wait(TimeSpan.FromSeconds(30));
            return Captions("Worked in the end");
        });
        App.Llm.Returns(GistOutput());
        StartApp();
        var id = await Api.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct).ItemIdAsync();
        await UntilAsync(
            async () =>
            {
                App.Time.Advance(TimeSpan.FromMinutes(2));
                return (await Api.GetItemAsync(id, Ct)).Status == "failed";
            },
            "the item failed");
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}");
        ILocator[] both = [Rows(page).First, Gist(page)];
        foreach (var place in both)
        {
            await Expect(place).ToContainTextAsync("The language model service could not be reached.");
        }

        Volatile.Write(ref healthy, true);
        await both[inTheList ? 0 : 1].GetByRole(AriaRole.Button, new() { Name = "Retry" }).ClickAsync();

        foreach (var place in both)
        {
            await Expect(place).ToContainTextAsync("Reading the captions…");
            await Expect(place).Not.ToContainTextAsync("could not be reached");
        }

        _gate.Set();
        foreach (var place in both)
        {
            await Expect(place).ToContainTextAsync("Worked in the end");
            await Expect(place).ToContainTextAsync("Suggestion: Watch");
        }
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S4_Deleting_another_gist_from_the_list_leaves_the_open_one(string engine)
    {
        var ids = await SeedGistsAsync(3);
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{ids[2]}");

        await Row(page, "Gist number 02").GetByRole(AriaRole.Button, new() { Name = "Delete" }).ClickAsync();
        await Button(page.GetByRole(AriaRole.Dialog), "Delete").ClickAsync();

        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(page).ToHaveURLAsync($"{Address}/items/{ids[2]}");
        await Expect(Title(page)).ToHaveTextAsync("Gist number 03");
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US2_S5_A_new_link_comes_in_on_top_and_the_open_gist_stays(string engine, string screen)
    {
        App.Captions.For("aaaaaaaaaaa", Captions("The new one"));
        App.Llm.Returns(GistOutput());
        var ids = await SeedGistsAsync(3);
        var page = await OpenAsync(engine, screen, $"/items/{ids[0]}");
        await Expect(Title(page)).ToHaveTextAsync("Gist number 01");

        await AddAsync(page.Locator("header"), "https://youtu.be/aaaaaaaaaaa");

        if (screen == Screens.Tablet)
        {
            await Expect(page.Locator(".strip-item").First.GetByRole(AriaRole.Link, new() { Name = "The new one" })).ToBeVisibleAsync();
        }
        else
        {
            await Expect(Rows(page)).ToHaveCountAsync(4);
            await Expect(Rows(page).First).ToContainTextAsync("The new one");
            await Expect(Rows(page).First).ToContainTextAsync("Suggestion: Watch");
        }

        await Expect(page).ToHaveURLAsync($"{Address}/items/{ids[0]}");
        await Expect(Title(page)).ToHaveTextAsync("Gist number 01");
        await Expect(page.GetByLabel("Paste a YouTube link")).ToHaveValueAsync(string.Empty);
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S5_A_wrong_link_is_refused_in_the_bar_and_a_known_one_opens(string engine)
    {
        Expected.Add("400");
        var ids = await SeedGistsAsync(2);
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{ids[0]}");

        await AddAsync(page.Locator("header"), "https://example.org/watch");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("That doesn't look like a YouTube video link.");
        await Expect(page.GetByRole(AriaRole.Alert)).ToBeInViewportAsync();
        await AddAsync(page.Locator("header"), "https://youtu.be/video000002");

        await Expect(page).ToHaveURLAsync($"{Address}/items/{ids[1]}");
        await Expect(Title(page)).ToHaveTextAsync("Gist number 02");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Expect(Rows(page)).ToHaveCountAsync(2);
    }

    [Theory]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Tablet)]
    public async Task US2_S6_An_item_without_a_gist_shows_its_state_in_its_place_until_the_gist_is_there(string engine, string screen)
    {
        App.Captions.For("aaaaaaaaaaa", () =>
        {
            _gate.Wait(TimeSpan.FromSeconds(30));
            return Captions("The slow one");
        });
        App.Captions.For("bbbbbbbbbbb", CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        App.Llm.Returns(GistOutput("What the slow one says."));
        StartApp();
        var slow = await Api.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct).ItemIdAsync();
        await Api.SubmitLinkAsync("https://youtu.be/bbbbbbbbbbb", Ct);
        var page = await OpenAsync(engine, screen);
        await Expect(Row(page, "bbbbbbbbbbb")).ToContainTextAsync("Couldn't make a gist");

        await Row(page, "bbbbbbbbbbb").GetByRole(AriaRole.Link).ClickAsync();
        await Expect(Gist(page)).ToContainTextAsync("This video has no captions in its own language.");
        await Expect(page.Locator(".video-column").GetByRole(AriaRole.Link, new() { Name = "Watch on YouTube" })).ToBeVisibleAsync();
        await Expect(page.Locator(".transcript-column")).ToHaveTextAsync(new Regex(@"^\s*$"));

        await page.GoBackAsync();
        await Row(page, "aaaaaaaaaaa").GetByRole(AriaRole.Link).ClickAsync();
        await Expect(page).ToHaveURLAsync($"{Address}/items/{slow}");
        await Expect(Gist(page)).ToContainTextAsync("Reading the captions…");
        _gate.Set();
        await Expect(Gist(page)).ToContainTextAsync("What the slow one says.");
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(60);
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US2_S7_Without_a_chosen_gist_the_full_list_stands_beside_an_invitation(string engine, string screen)
    {
        var ids = await SeedGistsAsync(2);
        var page = await OpenAsync(engine, screen);

        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(Row(page, "Gist number 02")).ToContainTextAsync("Suggestion: Watch");
        await Expect(Gist(page)).ToContainTextAsync("Choose a gist from the list, or paste a YouTube link");
        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(page.Locator(".transcript-column")).ToHaveCountAsync(0);
        await Expect(page.Locator(".video-column")).ToBeHiddenAsync(); // it is kept for the player (006 research R3)

        // The same after the open gist was deleted.
        await Row(page, "Gist number 02").GetByRole(AriaRole.Link).ClickAsync();
        await Expect(page).ToHaveURLAsync($"{Address}/items/{ids[1]}");
        await Button(Gist(page), "Delete").ClickAsync();
        await Button(page.GetByRole(AriaRole.Dialog), "Delete").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(Gist(page)).ToContainTextAsync("Choose a gist from the list, or paste a YouTube link");
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task US2_S8_An_older_gist_opens_without_moving_the_list_and_is_marked_when_one_gets_to_it(string engine)
    {
        StartApp();
        var old = await App.SeedGistAsync("aaaaaaaaaaa", "The old one", additions: [], cancellationToken: Ct);
        await App.SeedDoneItemsAsync(70, cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Laptop);
        await Expect(Rows(page)).ToHaveCountAsync(50);
        await List(page).EvaluateAsync("e => { e.scrollTop = 400; }");

        await AddAsync(page.Locator("header"), "https://youtu.be/aaaaaaaaaaa");

        await Expect(page).ToHaveURLAsync($"{Address}/items/{old}");
        await Expect(Title(page)).ToHaveTextAsync("The old one");
        await Expect(List(page).Locator("[aria-current]")).ToHaveCountAsync(0);
        await Expect(Rows(page)).ToHaveCountAsync(50); // it did not load up to it either
        Assert.Equal(400, await ScrolledAsync(List(page)));

        await Rows(page).Last.ScrollIntoViewIfNeededAsync();
        await Expect(Rows(page)).ToHaveCountAsync(71);
        await Expect(Row(page, "The old one").GetByRole(AriaRole.Link)).ToHaveAttributeAsync("aria-current", "page");
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    public async Task An_empty_library_says_what_Winnow_does_and_the_first_video_comes_in(string engine, string screen)
    {
        App.Captions.For("aaaaaaaaaaa", Captions("The first one"));
        App.Llm.Returns(GistOutput());
        var page = await OpenAsync(engine, screen);
        await Expect(page.GetByText("Nothing here yet.")).ToHaveCountAsync(1);

        await AddAsync(page.Locator("header"), "https://youtu.be/aaaaaaaaaaa");

        await Expect(Rows(page).First).ToContainTextAsync("The first one");
        await Expect(page.GetByText("Nothing here yet.")).ToHaveCountAsync(0);
        await Expect(Gist(page)).ToContainTextAsync("Choose a gist from the list");
        await Expect(page).ToHaveURLAsync(Address + "/"); // no gist opens by itself
    }
}
