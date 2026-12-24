using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>
/// Every page, phone and desktop sized, light and dark (FR-039, SC-008): nothing scrolls sideways, every control is at least
/// 44 px high, and the page follows the system colour scheme.
/// </summary>
[Trait("Category", "Playwright")]
public sealed class MobileLayoutTests : IAsyncLifetime
{
    private const string Done = "Jcl3--cbULk";
    private const string Failed = "fffffffffff";
    private readonly WinnowAppFactory _open = new();
    private readonly WinnowAppFactory _login = new WinnowAppFactory()
        .WithSetting("Auth:Mode", "forms")
        .WithSetting("Auth:Forms:Username", "owner")
        .WithSetting("Auth:Forms:PasswordHash", new Microsoft.AspNetCore.Identity.PasswordHasher<string>().HashPassword("winnow", "pw"));
    private PlaywrightHost? _host;
    private string _doneId = string.Empty;
    private string _failedId = string.Empty;

    public async ValueTask InitializeAsync()
    {
        _host = await PlaywrightHost.StartAsync();
        var content = FixtureCaptions.Load(Done, "en", TranscriptKind.Human, "en");
        var n = content.Segments.Count;
        _open.Captions.For(Done, CaptionResult.Success(content));
        _open.Captions.For(Failed, CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language, so there is nothing to summarise."));
        _open.Llm.Returns(new GistOutput(
            "A talk about creativity in schools, with a long enough summary to wrap onto several lines on a narrow phone screen.",
            [.. new[] { 0, n / 4, n / 2, 3 * n / 4 }.Select((p, i) => new KeyPointOutput($"Key point number {i + 1} with a reasonably long description so that it wraps", (int)content.Segments[p].StartSeconds, null))],
            "Teachers and parents.",
            []));
        _open.Llm.ReturnsVerdict("skim", "It is thoughtful but long.", jumpTo: "K3");
        _open.UseKestrel(0);
        _open.StartServer();
        _login.UseKestrel(0);
        _login.StartServer();

        var submissions = _open.Services.GetRequiredService<SubmissionService>();
        _doneId = (await submissions.SubmitAsync($"https://youtu.be/{Done}", default)).Item!.Id;
        _failedId = (await submissions.SubmitAsync($"https://youtu.be/{Failed}", default)).Item!.Id;
        await _open.SeedDoneItemsAsync(3);
        var items = _open.Services.GetRequiredService<IItemRepository>();
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (DateTime.UtcNow < deadline
            && !((await items.GetAsync(_doneId, default))?.Status == ItemStatus.Done && (await items.GetAsync(_failedId, default))?.Status == ItemStatus.Failed))
        {
            await Task.Delay(50);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        _open.Dispose();
        _login.Dispose();
    }

    private const string Controls = "a, button, input, summary";

    /// <summary>Visible controls shorter than 44 px, as readable descriptions. Links inside running text are exempt, as WCAG allows.</summary>
    private static async Task<List<string>> SmallControlsAsync(IPage page) =>
        [.. (await page.EvaluateAsync<string[]>(
            """
            (selector) => [...document.querySelectorAll(selector)]
              .filter(e => !e.closest('p') || e.matches('a.row-delete, a.row-title, a.button'))
              .filter(e => !e.matches('input[type=hidden]'))
              .map(e => ({ e, r: e.getBoundingClientRect() }))
              .filter(x => x.r.height > 0 && x.r.height < 43.5)
              .map(x => `${x.e.tagName.toLowerCase()}.${x.e.className} "${(x.e.textContent || x.e.getAttribute('name') || '').trim().slice(0, 30)}" ${Math.round(x.r.height)}px`)
            """,
            Controls))!];

    [Theory]
    [InlineData(360, 740, ColorScheme.Light)]
    [InlineData(360, 740, ColorScheme.Dark)]
    [InlineData(1280, 800, ColorScheme.Light)]
    [InlineData(1280, 800, ColorScheme.Dark)]
    public async Task SC008_every_page_fits_the_screen_has_big_controls_and_follows_the_colour_scheme(int width, int height, ColorScheme scheme)
    {
        await using var context = await _host!.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = width, Height = height },
            IsMobile = width < 600,
            HasTouch = width < 600,
            ColorScheme = scheme,
        });
        var page = await context.NewPageAsync();
        var pages = new List<(string Name, string Url)>
        {
            ("library", _open.ServerAddress + "/"),
            ("item (gist)", _open.ServerAddress + $"/items/{_doneId}"),
            ("item (failed)", _open.ServerAddress + $"/items/{_failedId}"),
            ("delete confirmation", _open.ServerAddress + $"/items/{_doneId}/delete"),
            ("login", _login.ServerAddress + "/login"),
            ("access denied", _login.ServerAddress + "/access-denied"),
            ("sign-in problem", _login.ServerAddress + "/auth-error"),
        };

        var problems = new List<string>();
        foreach (var (name, url) in pages)
        {
            await page.GotoAsync(url);
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            if (name == "item (gist)")
            {
                await page.Locator(".transcript summary").ClickAsync(); // the transcript is part of this page
            }

            if (!await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"))
            {
                problems.Add($"{name}: scrolls sideways");
            }

            problems.AddRange((await SmallControlsAsync(page)).Select(c => $"{name}: small control {c}"));
            var background = await page.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor");
            var dark = background is "rgb(12, 10, 9)";
            if (dark != (scheme == ColorScheme.Dark))
            {
                problems.Add($"{name}: background {background} does not match the {scheme} scheme");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public async Task The_placeholder_of_a_deleted_video_does_not_push_the_page_down()
    {
        var page = await _host!.NewPhonePageAsync();
        // YouTube's placeholder is 4:3; the thumbnail of a video is 16:9.
        await page.Context.RouteAsync("https://i.ytimg.com/**", r => r.FulfillAsync(new RouteFulfillOptions
        {
            ContentType = "image/svg+xml",
            Body = "<svg xmlns='http://www.w3.org/2000/svg' width='120' height='90'/>",
        }));

        foreach (var (path, image) in new[] { ($"/items/{_doneId}", "img.thumb"), ("/", "img.thumb-sm") })
        {
            await page.GotoAsync(_open.ServerAddress + path);
            await page.WaitForFunctionAsync("(selector) => document.querySelector(selector).naturalWidth === 120", image);
            var box = await page.Locator(image).First.BoundingBoxAsync();
            Assert.Equal(16.0 / 9, box!.Width / box.Height, 0.05);
        }
    }
}
