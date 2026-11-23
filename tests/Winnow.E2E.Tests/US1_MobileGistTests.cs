using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>
/// The whole app in a real browser at phone size (FR-039). Needs a Chromium that Playwright has installed
/// (<c>dotnet build</c>, then <c>pwsh bin/Debug/net10.0/playwright.ps1 install chromium</c>); without one the tests skip.
/// </summary>
[Trait("Category", "Playwright")]
public sealed class US1_MobileGistTests : IAsyncLifetime
{
    private const string Video = "iG9CE55wbtY";
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);
    private static string? Unavailable; // set once, so the other tests skip at once
    private readonly WinnowAppFactory _app = new();
    private readonly ManualResetEventSlim _gate = new(false);
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public async ValueTask InitializeAsync()
    {
        Assert.SkipWhen(Unavailable is not null, Unavailable ?? string.Empty);
        try
        {
            _playwright = await Playwright.CreateAsync().WaitAsync(StartupTimeout);
            _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true }).WaitAsync(StartupTimeout);
        }
        catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
        {
            Unavailable = "Playwright's Chromium is not available: " + ex.Message.Split('\n')[0];
            Assert.Skip(Unavailable);
        }

        var content = FixtureCaptions.Load(Video, "en", TranscriptKind.Human, "en");
        _app.Captions.For(Video, () =>
        {
            _gate.Wait(TimeSpan.FromSeconds(30));
            return CaptionResult.Success(content);
        });
        var n = content.Segments.Count;
        var starts = new[] { 0, n / 4, n / 2, 3 * n / 4 }.Select(i => (int)Math.Floor(content.Segments[i].StartSeconds)).ToArray();
        _app.Llm.Returns(new GistOutput(
            "A talk about creativity in schools.",
            [.. starts.Select((s, i) => new KeyPointOutput($"Key point {i + 1}", s, null, false))],
            "watch",
            "Worth the time.",
            "Teachers."));
        _app.UseKestrel(0);
        _app.StartServer();
    }

    public async ValueTask DisposeAsync()
    {
        _gate.Set();
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
        _app.Dispose();
    }

    [Fact]
    public async Task US1_Mobile_paste_a_link_watch_it_progress_and_read_the_gist_without_reloading()
    {
        await using var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 360, Height = 740 },
            IsMobile = true,
            HasTouch = true,
        });
        var page = await context.NewPageAsync();
        await page.GotoAsync(_app.ServerAddress + "/");

        await page.FillAsync("#url", $"https://youtu.be/{Video}");
        await page.ClickAsync("button[type=submit]");
        await page.WaitForSelectorAsync("[data-status=fetchingcaptions]");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("Reading the captions", await page.InnerTextAsync("main"));

        // From here on, nothing may be requested except the event stream (no timer-driven polling).
        var requests = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.ResourceType != "image")
            {
                requests.Add(new Uri(request.Url).AbsolutePath);
            }
        };
        var navigations = 0;
        page.FrameNavigated += (_, _) => navigations++;

        _gate.Set();
        await page.WaitForSelectorAsync("[data-status=done]", new PageWaitForSelectorOptions { Timeout = 20_000 });
        await Task.Delay(1500); // room for any stray polling to show up

        Assert.Contains("A talk about creativity in schools.", await page.InnerTextAsync("main"));
        Assert.Equal(0, navigations);
        Assert.All(requests, r => Assert.True(Array.IndexOf(new[] { "/events", "/items/" + page.Url.Split('/')[^1] + "/transcript" }, r) >= 0, "Unexpected request: " + r));
        Assert.DoesNotContain(requests, r => r.EndsWith("/status", StringComparison.Ordinal));

        var firstPoint = page.Locator(".key-points li").First.Locator("a.time");
        Assert.Matches($@"watch\?v={Video}&t=\d+s$", await firstPoint.GetAttributeAsync("href"));

        await page.ClickAsync(".transcript summary");
        Assert.True(await page.Locator(".transcript[open]").IsVisibleAsync());
        Assert.True(await page.Locator(".segments li").First.IsVisibleAsync());

        var noHorizontalScroll = await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth");
        Assert.True(noHorizontalScroll, "The page scrolls horizontally at 360 px.");
    }

    [Fact]
    public async Task US1_Mobile_touch_targets_are_at_least_44_pixels()
    {
        await using var context = await _browser!.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 360, Height = 740 }, HasTouch = true });
        var page = await context.NewPageAsync();
        await page.GotoAsync(_app.ServerAddress + "/");

        foreach (var selector in new[] { "#url", "button[type=submit]" })
        {
            var box = await page.Locator(selector).BoundingBoxAsync();
            Assert.NotNull(box);
            Assert.True(box.Height >= 44, $"{selector} is {box.Height}px tall");
        }
    }
}
