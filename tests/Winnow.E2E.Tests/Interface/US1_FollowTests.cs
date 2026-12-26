using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US1 on a phone: submit a link and follow it until its gist is there, or its failure.</summary>
public sealed class US1_FollowTests : InterfaceTest
{
    private const string Video = "aaaaaaaaaaa";
    private readonly ManualResetEventSlim _captions = new(false);
    private readonly ManualResetEventSlim _verdict = new(false);

    public override async ValueTask DisposeAsync()
    {
        _captions.Set();
        _verdict.Set();
        await base.DisposeAsync();
        _captions.Dispose();
        _verdict.Dispose();
    }

    private void Wait(string video, Func<CaptionResult> result) => App.Captions.For(video, () =>
    {
        _captions.Wait(TimeSpan.FromSeconds(30));
        return result();
    });

    [Theory]
    [EveryEngine]
    public async Task US1_S1_A_submitted_link_appears_on_top_and_changes_by_itself_until_its_suggestion_is_there(string engine)
    {
        Wait(Video, () => Captions());
        App.Llm.Returns(GistOutput()).ReturnsVerdictAfter(_verdict, "skip", "The gist has it all.");
        StartApp();
        await App.SeedDoneItemsAsync(1);
        var page = await OpenAsync(engine, Screens.Phone);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await MarkPageAsync(page);

        await AddAsync(page, $"https://youtu.be/{Video}");

        var row = Rows(page).First;
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(row).ToContainTextAsync("Reading the captions…");
        await Expect(row.GetByRole(AriaRole.Link, new() { Name = "youtube.com/watch?v=" + Video })).ToBeVisibleAsync(); // no title yet
        await Expect(row.Locator("img")).ToHaveAttributeAsync("src", new Regex($"^https://i\\.ytimg\\.com/.*{Video}"));
        await Expect(page.GetByLabel("Paste a YouTube link")).ToHaveValueAsync(string.Empty);

        _captions.Set();
        await Expect(row).ToContainTextAsync("Writing the gist…", new() { Timeout = Soon });
        await Expect(row.GetByRole(AriaRole.Link, new() { Name = "A clip" })).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync("A channel · 10:00");

        _verdict.Set();
        await Expect(row).ToContainTextAsync("Suggestion: Skip", new() { Timeout = Soon });
        await Expect(row).Not.ToContainTextAsync("…");
        await AssertNotReloadedAsync(page);
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S1_The_page_of_an_item_follows_it_as_well_and_then_shows_the_gist(string engine)
    {
        Wait(Video, () => Captions());
        App.Llm.Returns(GistOutput("What the clip says.")).ReturnsVerdictAfter(_verdict, "watch", "All of it is good.");
        var page = await OpenAsync(engine, Screens.Phone);
        await AddAsync(page, $"https://youtu.be/{Video}");

        await Rows(page).First.GetByRole(AriaRole.Link).ClickAsync();
        await Expect(Gist(page)).ToContainTextAsync("Reading the captions…");
        await Expect(Gist(page).GetByRole(AriaRole.Link, new() { Name = "Watch on YouTube" })).ToBeVisibleAsync();
        await MarkPageAsync(page);

        _captions.Set();
        await Expect(Gist(page)).ToContainTextAsync("Writing the gist…", new() { Timeout = Soon });
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("A clip");
        _verdict.Set();

        await Expect(Gist(page)).ToContainTextAsync("What the clip says.", new() { Timeout = Soon });
        await OpenSuggestionAsync(page);
        await Expect(Gist(page)).ToContainTextAsync("All of it is good.");
        await Expect(page).ToHaveTitleAsync("A clip · Winnow");
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task Three_links_in_a_row_have_rows_of_their_own_each_with_its_own_state(string engine)
    {
        Wait("aaaaaaaaaaa", () => Captions("The slow one"));
        App.Captions.For("bbbbbbbbbbb", CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        App.Captions.For("ccccccccccc", Captions("The quick one"));
        App.Llm.Returns(GistOutput()).Returns(GistOutput());
        var page = await OpenAsync(engine, Screens.Phone);

        foreach (var video in new[] { "aaaaaaaaaaa", "bbbbbbbbbbb", "ccccccccccc" })
        {
            await AddAsync(page, $"https://youtu.be/{video}");
            await Expect(page.GetByLabel("Paste a YouTube link")).ToHaveValueAsync(string.Empty);
        }

        await Expect(Rows(page)).ToHaveCountAsync(3);
        await Expect(Rows(page).Nth(0)).ToContainTextAsync("Suggestion: Watch");
        await Expect(Rows(page).Nth(0)).ToContainTextAsync("The quick one");
        await Expect(Rows(page).Nth(1)).ToContainTextAsync("This video has no captions in its own language.");
        await Expect(Rows(page).Nth(2)).ToContainTextAsync("Reading the captions…");

        _captions.Set();
        await Expect(Rows(page).Nth(2)).ToContainTextAsync("Suggestion: Watch");
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S7_A_link_that_is_no_video_is_refused_at_the_field_and_stays_in_it(string engine)
    {
        Expected.Add("400"); // the browser reports the refusal
        var page = await OpenAsync(engine, Screens.Phone);
        var field = page.GetByLabel("Paste a YouTube link");

        await AddAsync(page, "https://example.org/watch");

        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("That doesn't look like a YouTube video link.");
        await Expect(field).ToHaveValueAsync("https://example.org/watch");
        await Expect(field).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(field).ToHaveAccessibleDescriptionAsync("That doesn't look like a YouTube video link.");
        await Expect(Rows(page)).ToHaveCountAsync(0);

        await field.FillAsync("https://example.org/watch?");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0); // gone as soon as it is corrected
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S7_A_video_that_is_there_already_opens_instead_of_being_added_again(string engine)
    {
        StartApp();
        var id = await App.SeedGistAsync(Video, "Known already");
        await App.SeedDoneItemsAsync(2);
        var page = await OpenAsync(engine, Screens.Phone);
        await Expect(Rows(page)).ToHaveCountAsync(3);

        await AddAsync(page, $"https://www.youtube.com/watch?v={Video}&t=42s");

        await Expect(page).ToHaveURLAsync($"{Address}/items/{id}", new() { Timeout = Soon });
        await Expect(Gist(page)).ToContainTextAsync("TL;DR of Known already.", new() { Timeout = Soon });
        await page.GoBackAsync();
        await Expect(Rows(page)).ToHaveCountAsync(3);
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S8_A_failure_says_why_in_the_library_and_on_its_page_and_offers_no_retry_that_cannot_help(string engine)
    {
        App.Captions.For(Video, CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        var page = await OpenAsync(engine, Screens.Phone);
        await AddAsync(page, $"https://youtu.be/{Video}");

        await Expect(Rows(page).First).ToContainTextAsync("Couldn't make a gist");
        await Expect(Rows(page).First).ToContainTextAsync("This video has no captions in its own language.");
        await Expect(Rows(page).GetByRole(AriaRole.Button, new() { Name = "Retry" })).ToHaveCountAsync(0);

        await Rows(page).First.GetByRole(AriaRole.Link).ClickAsync(); // its link stands in for the title that it never got
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync(Video);
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Name = "Couldn't make a gist" })).ToBeVisibleAsync();
        await Expect(Gist(page)).ToContainTextAsync("This video has no captions in its own language.");
        await Expect(Button(Gist(page), "Retry")).ToHaveCountAsync(0);
        await Expect(Button(Gist(page), "Delete")).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(true)]
    [EveryEngine(false)]
    public async Task US1_S8_A_temporary_failure_can_be_retried_in_the_library_and_on_its_page(string engine, bool inTheLibrary)
    {
        var healthy = false;
        App.Captions.For(Video, () => Volatile.Read(ref healthy)
            ? Captions("Worked in the end")
            : CaptionResult.Failed(FailureCode.ProviderUnavailable, "The language model service could not be reached."));
        App.Llm.Returns(GistOutput());
        var page = await OpenAsync(engine, Screens.Phone);
        await AddAsync(page, $"https://youtu.be/{Video}");
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await FailForGoodAsync((await Api.GetLibraryAsync(Ct))[0].Id);
        if (!inTheLibrary)
        {
            await Rows(page).First.GetByRole(AriaRole.Link).ClickAsync();
        }

        var place = inTheLibrary ? Rows(page).First : Gist(page);
        await Expect(place).ToContainTextAsync("The language model service could not be reached.");
        Volatile.Write(ref healthy, true);
        await place.GetByRole(AriaRole.Button, new() { Name = "Retry" }).ClickAsync();

        await Expect(place).ToContainTextAsync("Suggestion: Watch");
        await Expect(place).Not.ToContainTextAsync("could not be reached");
        await Expect(place.GetByRole(AriaRole.Button, new() { Name = "Retry" })).ToHaveCountAsync(0);
    }
}
