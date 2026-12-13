using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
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
    private readonly WinnowAppFactory _app = new();
    private readonly ManualResetEventSlim _gate = new(false);
    private PlaywrightHost? _host;
    private IBrowser? _browser;

    public async ValueTask InitializeAsync()
    {
        _host = await PlaywrightHost.StartAsync();
        _browser = _host.Browser;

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
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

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
        await page.WaitForSelectorAsync(".rows [data-status=fetchingcaptions]");
        Assert.Contains("Reading the captions", await page.InnerTextAsync("main"));

        // Open the item from its row on the home page.
        await page.ClickAsync(".row-title");
        await page.WaitForSelectorAsync("article[data-status=fetchingcaptions]");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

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

        // The links in a key point have a full tap size but leave the lines of its text evenly spaced.
        var uneven = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('.key-points li')].flatMap(li => {
              const links = [...li.querySelectorAll('a')].filter(a => a.getBoundingClientRect().height < 44).map(a => 'short link: ' + a.textContent);
              const text = li.querySelector('.kp-text');
              text.textContent = 'several words that wrap onto more than one line at phone width '.repeat(3);
              const tops = [...text.getClientRects()].map(r => r.top);
              const gaps = tops.slice(1).map((top, i) => Math.round(top - tops[i]));
              return links.concat(gaps.length < 2 || gaps.some(gap => gap !== gaps[0]) ? ['line gaps: ' + gaps.join(',')] : []);
            })
            """);
        Assert.Empty(uneven);

        await page.ClickAsync(".transcript summary");
        Assert.True(await page.Locator(".transcript[open]").IsVisibleAsync());
        Assert.True(await page.Locator(".segments li").First.IsVisibleAsync());

        var noHorizontalScroll = await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth");
        Assert.True(noHorizontalScroll, "The page scrolls horizontally at 360 px.");
    }

    [Fact]
    public async Task US1_A_gist_finished_while_the_page_was_not_connected_still_appears()
    {
        await using var context = await _browser!.NewContextAsync();
        var page = await context.NewPageAsync();
        var connecting = new TaskCompletionSource<IRoute>(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/events**", route => connecting.TrySetResult(route));
        var id = await SubmitAsync();
        await page.GotoAsync($"{_app.ServerAddress}/items/{id}");
        Assert.Equal(0, await page.Locator("[data-status=done]").CountAsync());

        // The page is drawn and its stream is held back: the video finishes in between.
        var stream = await connecting.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        _gate.Set();
        await WaitForDoneAsync(id);
        await stream.ContinueAsync();

        await page.WaitForSelectorAsync("[data-status=done]", new PageWaitForSelectorOptions { Timeout = 5_000 });
        await page.WaitForSelectorAsync(".transcript summary", new PageWaitForSelectorOptions { Timeout = 5_000 });
    }

    [Fact]
    public async Task US1_The_transcript_appears_when_the_gist_is_finished_right_after_another_update()
    {
        await using var context = await _browser!.NewContextAsync();
        var page = await context.NewPageAsync();
        var id = await SubmitAsync();
        await page.GotoAsync($"{_app.ServerAddress}/items/{id}");

        // htmx connects new content only after its settle delay (20 ms). Stretched here, so the last update falls inside it.
        await page.EvaluateAsync("htmx.config.defaultSettleDelay = 3000");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.RunAndWaitForResponseAsync(
            () =>
            {
                _app.Services.GetRequiredService<IItemEvents>().Publish(new ItemChange(id, ItemChangeKind.Updated));
                return Task.CompletedTask;
            },
            response => response.Url.EndsWith("/transcript", StringComparison.Ordinal));
        await Task.Delay(200, TestContext.Current.CancellationToken);
        _gate.Set();

        await page.WaitForSelectorAsync(".transcript summary", new PageWaitForSelectorOptions { Timeout = 10_000 });
    }

    private async Task<string> SubmitAsync()
    {
        using var http = new HttpClient();
        var response = await http.PostAsJsonAsync(_app.ServerAddress + "/api/v1/items", new { url = $"https://youtu.be/{Video}" }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(TestContext.Current.CancellationToken)).GetProperty("item").GetProperty("id").GetString()!;
    }

    private async Task WaitForDoneAsync(string id)
    {
        var items = _app.Services.GetRequiredService<IItemRepository>();
        for (var i = 0; i < 200; i++)
        {
            if ((await items.GetAsync(id, TestContext.Current.CancellationToken))?.Status == ItemStatus.Done)
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The item never finished.");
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
