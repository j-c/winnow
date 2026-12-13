using Microsoft.Extensions.DependencyInjection;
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
    public async Task US2_A_late_answer_about_a_new_row_does_not_undo_a_newer_live_update()
    {
        var page = await _host!.NewPhonePageAsync();
        var late = await HoldAnswerAsync(page, "**/items/*/status?view=row");
        await page.GotoAsync(_app.ServerAddress + "/");
        await SubmitAsync(page, Slow);
        var release = await late.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        _slowGate.Set();
        var row = page.Locator(".rows li").First;
        await Assertions.Expect(row.Locator("[data-status=done]")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        await release();

        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.Equal(1, await row.Locator("[data-status=done]").CountAsync());
    }

    [Fact]
    public async Task US2_A_late_answer_to_retry_does_not_undo_a_newer_live_update()
    {
        _app.Captions.For(Broken, () => _providerHealthy
            ? CaptionResult.Success(new CaptionContent(
                new VideoDetails("Retried", "Chan", null, 600, null, null),
                "en",
                TranscriptKind.Human,
                [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]))
            : CaptionResult.Failed(FailureCode.ProviderUnavailable, "The language model service could not be reached."));
        var page = await _host!.NewPhonePageAsync();
        var late = await HoldAnswerAsync(page, "**/items/*/retry?view=row");
        await page.GotoAsync(_app.ServerAddress + "/");
        await SubmitAsync(page, Broken);
        var row = page.Locator(".rows li").First;
        for (var i = 0; i < 60 && !await row.Locator("button.retry").IsVisibleAsync(); i++)
        {
            _app.Time.Advance(TimeSpan.FromMinutes(2));
            await Task.Delay(300, TestContext.Current.CancellationToken);
        }

        _providerHealthy = true;
        await row.Locator("button.retry").ClickAsync();
        var release = await late.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await Assertions.Expect(row.Locator("[data-status=done]")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        await release();

        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.Equal(1, await row.Locator("[data-status=done]").CountAsync());
    }

    [Fact]
    public async Task US2_A_video_added_to_the_page_and_finished_while_the_phone_was_disconnected_is_updated_on_reconnect()
    {
        var page = await _host!.NewPhonePageAsync();
        var connections = 0;
        var reconnecting = new TaskCompletionSource<IRoute>(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/events**", async route =>
        {
            if (Interlocked.Increment(ref connections) == 1)
            {
                // The first connection ends; the browser tries again after two seconds.
                await route.FulfillAsync(new() { ContentType = "text/event-stream", Body = "retry: 2000\n: connected\n\n" });
                return;
            }

            reconnecting.TrySetResult(route);
        });
        await page.GotoAsync(_app.ServerAddress + "/");
        await SubmitAsync(page, Slow);
        var row = page.Locator(".rows li").First;
        await Assertions.Expect(row.Locator("[data-status=fetchingcaptions]")).ToBeVisibleAsync(new() { Timeout = 10_000 });

        var stream = await reconnecting.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        _slowGate.Set();
        var items = _app.Services.GetRequiredService<IItemRepository>();
        while ((await items.ListUnfinishedAsync(TestContext.Current.CancellationToken)).Count > 0)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        await stream.ContinueAsync();

        await Assertions.Expect(row.Locator("[data-status=done]")).ToBeVisibleAsync(new() { Timeout = 5_000 });
    }

    /// <summary>Lets the server answer at once, but gives the browser that answer only when the returned action is called.</summary>
    private static async Task<TaskCompletionSource<Func<Task>>> HoldAnswerAsync(IPage page, string url)
    {
        var held = new TaskCompletionSource<Func<Task>>(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync(url, async route =>
        {
            // An answer drawn before the item finished, whatever the server would say by now.
            var answer = await route.FetchAsync();
            var body = (await answer.TextAsync()).Replace("data-status=\"done\"", "data-status=\"queued\"", StringComparison.Ordinal);
            held.TrySetResult(() => route.FulfillAsync(new() { Response = answer, Body = body }));
        });
        return held;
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
