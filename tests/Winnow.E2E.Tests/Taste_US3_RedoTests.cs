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
    public async Task US3_Mobile_suggest_again_shows_the_new_suggestion_without_reloading()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], reason: "The old reason.");
        _app.Llm.ReturnsVerdictAfter(_gate, "skip", "The new reason.");
        await using var context = await _host!.Browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 360, Height = 740 }, HasTouch = true, IsMobile = true });
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{_app.ServerAddress}/items/{id}");
        await page.EvaluateAsync("window.notReloaded = true");

        var again = page.GetByText("Suggest again");
        Assert.True((await again.BoundingBoxAsync())!.Height >= 44, "the touch target is too small");
        await again.TapAsync();
        await page.GetByText("Making a new suggestion…").WaitForAsync();
        await Assertions.Expect(page.GetByText("The old reason.")).ToBeVisibleAsync();
        _gate.Set();
        await page.GetByText("The new reason.").WaitForAsync();

        await Assertions.Expect(page.GetByText("Making a new suggestion…")).ToHaveCountAsync(0);
        Assert.True(await page.EvaluateAsync<bool>("window.notReloaded === true"));
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
    }
}
