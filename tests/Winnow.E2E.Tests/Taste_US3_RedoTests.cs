using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>Spec 003 US3 in a real browser on a phone-sized screen: a new suggestion arrives by itself.</summary>
[Trait("Category", "Playwright")]
public sealed class Taste_US3_RedoTests : IAsyncLifetime
{
    private readonly WinnowAppFactory _app = new();
    private readonly ManualResetEventSlim _gate = new(false);
    private PlaywrightHost? _host;

    public async ValueTask InitializeAsync()
    {
        _host = await PlaywrightHost.StartAsync();
        _app.UseKestrel(0);
        _app.StartServer();
    }

    public async ValueTask DisposeAsync()
    {
        _gate.Set();
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        _app.Dispose();
        _gate.Dispose();
    }

    [Fact]
    public async Task US3_Mobile_suggest_again_shows_the_new_suggestion_by_itself()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], reason: "The old reason.");
        _app.Llm.ReturnsVerdictAfter(_gate, "skip", "The new reason.");
        await using var context = await _host!.Browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 360, Height = 740 }, HasTouch = true, IsMobile = true });
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{_app.ServerAddress}/items/{id}");
        var again = page.GetByText("Suggest again");
        Assert.True((await again.BoundingBoxAsync())!.Height >= 44, "the touch target is too small");
        await again.TapAsync();
        await page.GetByText("Making a new suggestion…").WaitForAsync();
        await page.EvaluateAsync("window.notReloaded = true");
        await Assertions.Expect(page.GetByText("The old reason.")).ToBeVisibleAsync();
        _gate.Set();
        await page.GetByText("The new reason.").WaitForAsync();

        await Assertions.Expect(page.GetByText("Making a new suggestion…")).ToHaveCountAsync(0);
        Assert.True(await page.EvaluateAsync<bool>("window.notReloaded === true"));
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
    }

    [Fact]
    public async Task Suggest_again_also_works_on_a_page_that_was_open_while_its_gist_was_made()
    {
        // Its live stream is closed when the gist is finished, so that nothing is redrawn while it is read.
        _app.Captions.For("bbbbbbbbbbb", Winnow.Core.Abstractions.CaptionResult.Success(new Winnow.Core.Abstractions.CaptionContent(
            new Winnow.Core.Items.VideoDetails("A clip", "A channel", null, 600, null, null), "en", Winnow.Core.Transcripts.TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new Winnow.Core.Transcripts.TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i}"))])));
        _app.Llm.Returns(new Winnow.Core.Gists.GistOutput("A gist.", [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "Anyone.", []));
        _app.Llm.ReturnsVerdictAfter(_gate, "watch", "The first reason.");
        var page = await _host!.NewPhonePageAsync();
        await page.GotoAsync(_app.ServerAddress);
        await page.FillAsync("#url", "https://youtu.be/bbbbbbbbbbb");
        await page.Keyboard.PressAsync("Enter");
        await page.Locator(".row-title").First.TapAsync();
        await page.GetByText("Writing the gist").WaitForAsync();
        _gate.Set();
        await page.GetByText("The first reason.").WaitForAsync();

        _app.Llm.ReturnsVerdict("skip", "The second reason.");
        await page.GetByText("Suggest again").TapAsync();

        await page.GetByText("The second reason.").WaitForAsync();
        await Assertions.Expect(page.GetByText("Making a new suggestion…")).ToHaveCountAsync(0);
    }
}
