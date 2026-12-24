using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>Spec 003 US4 in a real browser on a phone-sized screen.</summary>
[Trait("Category", "Playwright")]
public sealed class Taste_US4_TastePageTests : IAsyncLifetime
{
    private readonly WinnowAppFactory _app = new();
    private PlaywrightHost? _host;
    private IPage _page = null!;

    public async ValueTask InitializeAsync()
    {
        _host = await PlaywrightHost.StartAsync();
        _app.UseKestrel(0);
        _app.StartServer();
        var ratings = _app.Services.GetRequiredService<RatingService>();
        for (var i = 0; i < 25; i++)
        {
            var id = await _app.SeedGistAsync($"video{i:000000}", $"A rather long title of the video with number {i:00} that needs two lines on a phone", additions: []);
            await ratings.RateAsync(id, new RatingInput(Verdict.Skip, [RatingReason.GistWasEnough, RatingReason.NotMyInterest], i % 2 == 0 ? "A-word-without-any-spaces-that-is-wider-than-the-whole-screen-of-a-phone" : null, null, null), default);
            _app.Time.Advance(TimeSpan.FromSeconds(1));
            if (i == 24)
            {
                await _app.Services.GetRequiredService<ITasteRepository>().RemoveKeepingRatingAsync(id, _app.Time.GetUtcNow(), default);
            }
        }

        _page = await _host.NewPhonePageAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        _app.Dispose();
    }

    private ILocator Button(string name) => _page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator Link(string name) => _page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    private async Task AssertFitsAsync()
    {
        Assert.True(await _page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"), "no sideways scrolling on " + _page.Url);
        var small = await _page.EvaluateAsync<string[]>(
            "[...document.querySelectorAll('header a, main button, main .button, main .chip, main summary, main .row-delete, main textarea')].filter(e => e.offsetParent && e.getBoundingClientRect().height < 43.5).map(e => e.outerHTML)");
        Assert.Empty(small);
    }

    [Fact]
    public async Task US4_Mobile_the_description_is_changed_and_reset_after_a_question()
    {
        await _page.GotoAsync(_app.ServerAddress);
        await Link("Taste").TapAsync();
        await _page.GetByLabel("What is worth your time?").FillAsync("Only proofs.\nAnd ideas.");
        await AssertFitsAsync();
        await Button("Save").TapAsync();
        await Link("Back to the default…").TapAsync();
        await _page.GetByText("Go back to the default description?").WaitForAsync();
        await AssertFitsAsync();
        await Link("Cancel").TapAsync();
        await Assertions.Expect(_page.GetByLabel("What is worth your time?")).ToHaveValueAsync("Only proofs.\nAnd ideas.");

        await Link("Back to the default…").TapAsync();
        await Button("Back to the default").TapAsync();

        await Assertions.Expect(_page.GetByLabel("What is worth your time?")).ToHaveValueAsync(TasteText.Default);
    }

    [Fact]
    public async Task US4_Mobile_the_rating_of_a_deleted_gist_is_corrected_and_older_ones_come_while_scrolling()
    {
        await _page.GotoAsync(_app.ServerAddress + "/taste");
        var rows = _page.Locator("#ratings li[data-rating-id]");
        await Assertions.Expect(rows).ToHaveCountAsync(20);
        await AssertFitsAsync();
        await _page.Locator("#ratings .more").ScrollIntoViewIfNeededAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(25);

        await Assertions.Expect(rows.First).ToContainTextAsync("gist deleted");
        await rows.First.GetByText("Correct or remove").TapAsync();
        await _page.GetByText("You deleted this gist and kept your rating.").WaitForAsync();
        await AssertFitsAsync();
        await _page.Locator("label.chip", new() { HasText = "Watch" }).First.TapAsync();
        await _page.GetByText("Not my interest").TapAsync();
        await Button("Save").TapAsync();

        await Assertions.Expect(rows.First).ToContainTextAsync("You: Worth watching");
        await Assertions.Expect(rows.First).Not.ToContainTextAsync("Not my interest");
    }

    [Fact]
    public async Task US4_Mobile_export_then_forget_all_ratings_after_a_question()
    {
        await _page.GotoAsync(_app.ServerAddress + "/taste");
        var download = await _page.RunAndWaitForDownloadAsync(() => Link("Export").TapAsync());
        Assert.StartsWith("winnow-taste-", download.SuggestedFilename);
        await using (var file = File.OpenRead((await download.PathAsync())!))
        {
            Assert.Equal(25, (await JsonDocument.ParseAsync(file)).RootElement.GetProperty("ratings").GetArrayLength());
        }

        await Link("Forget all ratings…").TapAsync();
        await _page.GetByText("all 25 ratings").WaitForAsync();
        await AssertFitsAsync();
        await Button("Forget all ratings").TapAsync();

        await _page.GetByText("None yet.").WaitForAsync();
    }
}
