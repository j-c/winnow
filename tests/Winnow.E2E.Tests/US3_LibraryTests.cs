using System.Diagnostics;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>The library in a real browser at phone size: infinite scroll, delete with confirmation, instant duplicate (SC-006).</summary>
[Trait("Category", "Playwright")]
public sealed class US3_LibraryTests : IAsyncLifetime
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
    public async Task US3_Mobile_scrolling_to_the_end_loads_older_videos_a_page_at_a_time()
    {
        await _app.SeedDoneItemsAsync(45);
        var page = await _host!.NewPhonePageAsync();
        await page.GotoAsync(_app.ServerAddress + "/");
        var rows = page.Locator(".rows li:not(.more)");

        await Assertions.Expect(rows).ToHaveCountAsync(20);
        Assert.Contains("Seeded video 0000045", await rows.First.InnerTextAsync());

        await page.Locator(".rows li.more").ScrollIntoViewIfNeededAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(40);
        await page.Locator(".rows li.more").ScrollIntoViewIfNeededAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(45);
        await Assertions.Expect(page.Locator(".rows li.more")).ToHaveCountAsync(0);
        Assert.Contains("Seeded video 0000001", await rows.Last.InnerTextAsync());

        var noHorizontalScroll = await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth");
        Assert.True(noHorizontalScroll, "The page scrolls horizontally at 360 px.");
    }

    [Fact]
    public async Task US3_Mobile_delete_asks_first_and_cancel_keeps_the_video()
    {
        await _app.SeedDoneItemsAsync(2);
        var page = await _host!.NewPhonePageAsync();
        await page.GotoAsync(_app.ServerAddress + "/");
        var rows = page.Locator(".rows li");
        await Assertions.Expect(rows).ToHaveCountAsync(2);

        await rows.First.Locator("a.row-delete").ClickAsync();
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Delete this gist?");
        await page.ClickAsync("a.button.secondary"); // Cancel
        await page.GotoAsync(_app.ServerAddress + "/");
        await Assertions.Expect(rows).ToHaveCountAsync(2);

        await rows.First.Locator("a.row-delete").ClickAsync();
        await page.ClickAsync("button.danger");
        await Assertions.Expect(page).ToHaveURLAsync(_app.ServerAddress + "/");
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        await Assertions.Expect(rows.First).ToContainTextAsync("Seeded video 0000001");
    }

    [Fact]
    public async Task US3_Mobile_resubmitting_a_known_link_lands_on_the_existing_gist_within_two_seconds()
    {
        var videos = await _app.SeedDoneItemsAsync(3);
        var page = await _host!.NewPhonePageAsync();
        await page.GotoAsync(_app.ServerAddress + "/");
        await Assertions.Expect(page.Locator(".rows li")).ToHaveCountAsync(3);

        await page.FillAsync("#url", $"https://www.youtube.com/watch?v={videos[1]}&t=12s");
        var timer = Stopwatch.StartNew();
        await page.ClickAsync("#submit-box button[type=submit]");
        await page.WaitForURLAsync("**/items/*", new PageWaitForURLOptions { Timeout = 2000 });
        timer.Stop();

        Assert.True(timer.ElapsedMilliseconds < 2000, $"It took {timer.ElapsedMilliseconds} ms.");
        Assert.Contains("Seeded video 0000002", await page.TitleAsync());
    }
}
