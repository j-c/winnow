using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>Spec 003 US2 in a real browser on a phone-sized screen.</summary>
[Trait("Category", "Playwright")]
public sealed class Taste_US2_AdditionsTests : IAsyncLifetime
{
    private readonly WinnowAppFactory _app = new();
    private PlaywrightHost? _host;

    public async ValueTask InitializeAsync()
    {
        _host = await PlaywrightHost.StartAsync();
        _app.UseKestrel(0);
        _app.StartServer();
    }

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        _app.Dispose();
    }

    [Fact]
    public async Task US2_Mobile_the_list_fits_the_screen_names_filler_in_words_and_opens_the_video()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions:
        [
            new(20, new string('w', 90) + " without a single space to break at", AdditionKind.Filler),
            new(300, "how the measurement was repeated with two other samples until the numbers agreed", AdditionKind.Substance),
        ]);
        var page = await _host!.NewPhonePageAsync();
        await page.Context.RouteAsync("https://www.youtube.com/**", r => r.FulfillAsync(new RouteFulfillOptions { Body = "the video", ContentType = "text/html" }));
        await page.GotoAsync($"{_app.ServerAddress}/items/{id}");

        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"), "no sideways scrolling");
        await Assertions.Expect(page.Locator("#add-1 .badge")).ToHaveTextAsync("filler");
        await Assertions.Expect(page.Locator("#add-2 .badge")).ToHaveCountAsync(0);
        Assert.True((await page.Locator("#add-2 a.time").BoundingBoxAsync())!.Height >= 44, "the touch target is too small");

        var video = await page.Context.RunAndWaitForPageAsync(() => page.Locator("#add-2 a.time").TapAsync());

        Assert.EndsWith("t=300s", video.Url);
        var items = _app.Services.GetRequiredService<IItemRepository>();
        for (var i = 0; i < 200 && (await items.GetAsync(id, default))!.WatchedAt is null; i++)
        {
            await Task.Delay(25);
        }

        Assert.NotNull((await items.GetAsync(id, default))!.WatchedAt);
    }
}
