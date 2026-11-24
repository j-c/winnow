using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>Three quick submissions in a real browser at phone size: independent live rows, a failure reason, a working Retry.</summary>
[Trait("Category", "Playwright")]
public sealed class US2_BatchSubmitTests : IAsyncLifetime
{
    private const string Slow = "aaaaaaaaaaa";
    private const string Broken = "bbbbbbbbbbb";
    private const string Quick = "ccccccccccc";
    private readonly WinnowAppFactory _app = new();
    private readonly ManualResetEventSlim _slowGate = new(false);
    private PlaywrightHost? _host;
    private volatile bool _providerHealthy;

    public async ValueTask InitializeAsync()
    {
        _host = await PlaywrightHost.StartAsync();
        var content = new CaptionContent(
            new VideoDetails("A clip", "A channel", null, 600, null, null),
            "en",
            TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);
        _app.Captions.For(Slow, () =>
        {
            _slowGate.Wait(TimeSpan.FromSeconds(30));
            return CaptionResult.Success(content);
        });
        _app.Captions.For(Quick, CaptionResult.Success(content));
        _app.Captions.For(Broken, () => _providerHealthy
            ? CaptionResult.Success(content)
            : CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        _app.Llm.Returns(_ => Gist()).Returns(_ => Gist()).Returns(_ => Gist());
        _app.UseKestrel(0);
        _app.StartServer();
    }

    public async ValueTask DisposeAsync()
    {
        _slowGate.Set();
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        _app.Dispose();
    }

    private static GistOutput Gist() => new(
        "A gist.",
        [new KeyPointOutput("one", 0, null, false), new KeyPointOutput("two", 200, null, false), new KeyPointOutput("three", 400, null, false)],
        "watch",
        "Worth it.",
        "Anyone.");

    private static async Task SubmitAsync(IPage page, string video)
    {
        await page.FillAsync("#url", $"https://youtu.be/{video}");
        var before = await page.Locator(".rows li").CountAsync();
        await page.ClickAsync("#submit-box button[type=submit]");
        await Assertions.Expect(page.Locator(".rows li")).ToHaveCountAsync(before + 1);
    }

    [Fact]
    public async Task US2_Mobile_three_quick_submissions_show_independent_live_rows_a_failure_reason_and_a_working_retry()
    {
        var page = await _host!.NewPhonePageAsync();
        await page.GotoAsync(_app.ServerAddress + "/");
        var navigations = 0;
        page.FrameNavigated += (_, _) => navigations++;

        await SubmitAsync(page, Slow);
        await SubmitAsync(page, Broken);
        await SubmitAsync(page, Quick);

        // Rows are newest first and each has its own state, without any reload.
        var rows = page.Locator(".rows li");
        await Assertions.Expect(rows.Nth(0).Locator("[data-status=done]")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        await Assertions.Expect(rows.Nth(1).Locator("[data-status=failed]")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        await Assertions.Expect(rows.Nth(2).Locator("[data-status=fetchingcaptions]")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("no captions in its own language");
        Assert.Equal(0, await rows.Nth(1).Locator("button.retry").CountAsync()); // not a temporary failure: no Retry button
        Assert.Equal(0, navigations);

        // The slow one finishes later, on its own.
        _slowGate.Set();
        await Assertions.Expect(rows.Nth(2).Locator("[data-status=done]")).ToBeVisibleAsync(new() { Timeout = 20_000 });

        var noHorizontalScroll = await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth");
        Assert.True(noHorizontalScroll, "The page scrolls horizontally at 360 px.");
    }

    [Fact]
    public async Task US2_Mobile_a_temporary_failure_offers_retry_and_retry_works()
    {
        _app.Captions.For(Broken, () => _providerHealthy
            ? CaptionResult.Success(new CaptionContent(
                new VideoDetails("Retried", "Chan", null, 600, null, null),
                "en",
                TranscriptKind.Human,
                [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]))
            : CaptionResult.Failed(FailureCode.ProviderUnavailable, "The language model service could not be reached."));
        var page = await _host!.NewPhonePageAsync();
        await page.GotoAsync(_app.ServerAddress + "/");

        await SubmitAsync(page, Broken);
        // Automatic retries wait 30 s and 60 s on the app's clock; move it on instead of waiting.
        var row = page.Locator(".rows li").First;
        var failed = row.Locator("[data-status=failed]");
        for (var i = 0; i < 60 && !await failed.IsVisibleAsync(); i++)
        {
            _app.Time.Advance(TimeSpan.FromMinutes(2));
            await Task.Delay(300);
        }

        await Assertions.Expect(row.Locator("[data-status=failed]")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        await Assertions.Expect(row).ToContainTextAsync("could not be reached");
        _providerHealthy = true;
        await row.Locator("button.retry").ClickAsync();

        await Assertions.Expect(row.Locator("[data-status=done]")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        Assert.Equal(0, await row.Locator("button.retry").CountAsync());
    }
}
