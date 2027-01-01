using Microsoft.Playwright;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US4: what happens to the results when something changes while they are read (contracts/ui.md, "When something changes").</summary>
public sealed class US4_ChangesTests : SearchTest
{
    private const string Video = "aaaaaaaaaaa";
    private readonly ManualResetEventSlim _captions = new(false);

    public US4_ChangesTests() => Player = new StandIn();

    public override async ValueTask DisposeAsync()
    {
        _captions.Set();
        await base.DisposeAsync();
        _captions.Dispose();
    }

    private static ILocator Title(IPage page) => Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 });

    private static ILocator Row(IPage page, string title) => Rows(page).Filter(new() { HasText = title });

    /// <summary>A video whose gist is made as soon as the test sets <see cref="_captions"/>.</summary>
    private void Prepare(string title, string tldr = "Nothing special.")
    {
        App.Captions.For(Video, () =>
        {
            _captions.Wait(TimeSpan.FromSeconds(30));
            return Captions(title);
        });
        App.Llm.Returns(GistOutput(tldr));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    public async Task US4_S7_Adding_a_video_ends_the_search_and_shows_it_on_top_of_the_library(string engine, string screen)
    {
        Prepare("The new one");
        await StoreAsync([.. Others(30), new("Rye bread", Verdict: "watch")]);
        var page = await OpenSearchAsync(engine, screen);
        await SetAsync(page, "rye", "Watch");
        await ExpectTitlesAsync(page, "Rye bread");

        await AddAsync(page, $"https://youtu.be/{Video}");

        await Expect(Rows(page)).ToHaveCountAsync(32);
        await Expect(Rows(page).First).ToContainTextAsync(Video);
        await Expect(Rows(page).First).ToBeInViewportAsync();
        await IsNotSetAsync(page);
        await Expect(FiltersButton(page)).ToHaveAttributeAsync("aria-expanded", "false");
        if (screen == Screens.Phone)
        {
            await Expect(page.GetByLabel("Paste a YouTube link")).ToBeInViewportAsync(new() { Ratio = 1 }); // with what it says about the video
        }
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S7_So_does_a_video_that_was_shared_with_Winnow(string engine)
    {
        await StoreAsync([new("Pottery"), new("Rye bread")]);
        var page = await OpenSearchAsync(engine, Screens.Phone);
        await TypeAsync(page, "rye");
        await ExpectTitlesAsync(page, "Rye bread");

        await page.GotoAsync("/?added=1"); // where Winnow leads to when it has added what was shared

        await ExpectTitlesAsync(page, "Rye bread", "Pottery");
        await IsNotSetAsync(page);
        await page.ReloadAsync();
        await ExpectTitlesAsync(page, "Rye bread", "Pottery");
    }

    [Theory]
    [EveryEngine]
    public async Task A_link_that_is_there_already_opens_its_gist_and_the_search_stays(string engine)
    {
        await StoreAsync([new("Pottery"), new("Rye bread")]);
        var known = await App.SeedGistAsync(Video, "Known already", additions: [], cancellationToken: Ct);
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        await TypeAsync(page, "rye");
        await ExpectTitlesAsync(page, "Rye bread");

        await AddAsync(page, $"https://youtu.be/{Video}");

        await Expect(page).ToHaveURLAsync($"{Address}/items/{known}");
        await Expect(Title(page)).ToHaveTextAsync("Known already");
        await ExpectTitlesAsync(page, "Rye bread");
        await Expect(Field(page)).ToHaveValueAsync("rye");
    }

    [Theory]
    [EveryEngine]
    public async Task What_another_tab_adds_comes_in_as_soon_as_it_fits_and_ends_no_search_here(string engine)
    {
        Prepare("A clip", "All about rye.");
        await StoreAsync([new("Pottery"), new("Rye bread")]);
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        await TypeAsync(page, "rye");
        await ExpectTitlesAsync(page, "Rye bread");
        await page.EvaluateAsync(
            "() => { window.said = []; const place = document.querySelector('[role=status].visually-hidden'); new MutationObserver(() => said.push(place.textContent)).observe(place, { childList: true, subtree: true, characterData: true }) }");

        await Api.SubmitLinkAsync($"https://youtu.be/{Video}", Ct);
        await UntilAsync(async () => (await Api.SearchAsync(new { }, Ct)).Found.Exact == 3, "the video was added");
        await ExpectTitlesAsync(page, "Rye bread"); // nothing of it says anything about rye yet

        _captions.Set();
        await ExpectTitlesAsync(page, "A clip", "Rye bread");
        await Expect(Number(page)).ToHaveTextAsync("2 gists");
        await UntilAsync(async () => (await page.EvaluateAsync<string[]>("said")).Any(s => s.Contains("A clip: ", StringComparison.Ordinal)), "it was announced");
        Assert.Single(await page.EvaluateAsync<string[]>("said"), s => s.Contains("A clip: ", StringComparison.Ordinal));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task What_comes_in_above_does_not_move_the_rows_that_are_read(string engine, string screen)
    {
        Prepare("Rye in a clip");
        await StoreAsync(Enumerable.Range(1, 30).Select(n => new InventedGist($"Rye loaf {n:D2}")));
        var page = await OpenSearchAsync(engine, screen);
        await TypeAsync(page, "rye");
        await Expect(Number(page)).ToHaveTextAsync("30 gists");
        await ReadAsync(Row(page, "Rye loaf 15"), 40);

        _captions.Set();
        await Api.SubmitLinkAsync($"https://youtu.be/{Video}", Ct);

        await Expect(Rows(page)).ToHaveCountAsync(31);
        await Expect(Rows(page).First).ToContainTextAsync("Rye in a clip");
        await Expect(Number(page)).ToHaveTextAsync("31 gists");
        await StaysAsync(Row(page, "Rye loaf 15"), 40);
    }

    [Theory]
    [EveryEngine]
    public async Task A_gist_that_is_deleted_goes_at_once_and_the_next_row_has_the_focus(string engine)
    {
        var ids = await StoreAsync([new("Rye one"), new("Rye two"), new("Pottery"), new("Rye three"), new("Rye four")]);
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        await TypeAsync(page, "rye");
        await ExpectTitlesAsync(page, "Rye four", "Rye three", "Rye two", "Rye one");

        await Button(Row(page, "Rye three"), "Delete “Rye three”").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Button(page.GetByRole(AriaRole.Dialog), "Delete").FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await ExpectTitlesAsync(page, "Rye four", "Rye two", "Rye one");
        await Expect(Number(page)).ToHaveTextAsync("3 gists");
        await Expect(Row(page, "Rye two").GetByRole(AriaRole.Link)).ToBeFocusedAsync();

        await Api.DeleteGistAsync(ids[^1], Ct); // from another device: nothing moves the focus then
        await ExpectTitlesAsync(page, "Rye two", "Rye one");
        await Expect(Number(page)).ToHaveTextAsync("2 gists");
        await Expect(Row(page, "Rye two").GetByRole(AriaRole.Link)).ToBeFocusedAsync();
    }

    [Theory]
    [EveryEngine]
    public async Task A_gist_that_is_made_again_keeps_its_row(string engine)
    {
        App.Llm.Returns(GistOutput("Something else.")).ReturnsVerdict("skip", "The gist has it all.");
        await StoreAsync([new("Pottery"), new("Rye bread", Tldr: "The first of many.")]);
        var id = await App.SeedGistAsync(Video, "A clip", additions: [], verdict: "watch", cancellationToken: Ct); // with a "First point"
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
        var hasReadAgain = WatchReadingAgain(context, "/api/v1/items?");
        var page = await OpenAsync(context, "/");
        await hasReadAgain(); // after the change, the answer would be without this gist
        await TypeAsync(page, "first");
        await ExpectTitlesAsync(page, "A clip", "Rye bread");

        App.Time.AutoAdvanceAmount = TimeSpan.FromMilliseconds(1); // as a real clock: the server knows by the time that a gist is a new one
        await Api.ReprocessAsync(id, Ct);

        await Expect(Row(page, "A clip")).ToContainTextAsync("Suggestion: Skip"); // it says what is true now, and stays although nothing in it fits
        await ExpectTitlesAsync(page, "A clip", "Rye bread");
        await Expect(Number(page)).ToHaveTextAsync("2 gists");
        await page.ReloadAsync();
        await ExpectTitlesAsync(page, "Rye bread");
    }

    [Theory]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Tablet)]
    public async Task The_open_gist_and_its_video_go_on_whatever_is_searched_for(string engine, string screen)
    {
        await StoreAsync([new("Pottery"), new("Rye bread")]);
        var id = await App.SeedGistAsync(Video, "The open one", additions: [], cancellationToken: Ct);
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        await Gist(page).Locator(".moments").First.Locator(".time").First.ClickAsync();
        await Expect(Gist(page).Locator(".moment[aria-current]")).ToContainTextAsync("Now playing");
        await MarkPageAsync(page);

        if (screen == Screens.Tablet)
        {
            await Button(page, "Show the list").ClickAsync();
        }

        await TypeAsync(page, "rye");
        await Expect(Number(page)).ToHaveTextAsync("1 gist");
        await TypeAsync(page, "nothing at all");
        await Expect(Number(page)).ToHaveTextAsync("0 gists");

        await Expect(Title(page)).ToHaveTextAsync("The open one");
        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}");
        Assert.Equal(1, await StandIn.StateAsync(page)); // 1 is "playing"
        await AssertNotReloadedAsync(page);
    }
}
