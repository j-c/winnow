using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories;

/// <summary>
/// User story 2: several videos at once, live status, plain failure reasons, retry, restart (spec US2 scenarios S1–S7).
/// How a page shows it is tested in a browser (Winnow.E2E.Tests/Interface/US1_FollowTests.cs).
/// </summary>
public sealed class US2_TrackProcessingTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);
    private const string VideoA = "aaaaaaaaaaa";
    private const string VideoB = "bbbbbbbbbbb";
    private const string VideoC = "ccccccccccc";

    private readonly List<IDisposable> _disposables = [];
    private readonly Dictionary<string, ManualResetEventSlim> _gates = new();
    private WinnowAppFactory _app = null!;
    private HttpClient _browser = null!;

    public US2_TrackProcessingTests() => Start(new WinnowAppFactory());

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private void Start(WinnowAppFactory app)
    {
        _app = app;
        _browser = app.CreateBrowser();
        _disposables.Add(app);
        _disposables.Add(_browser);
    }

    public void Dispose()
    {
        foreach (var gate in _gates.Values)
        {
            gate.Set();
        }

        foreach (var disposable in Enumerable.Reverse(_disposables))
        {
            disposable.Dispose();
        }
    }

    private static CaptionContent Content() => new(
        new VideoDetails("Clip", "Chan", null, 600, null, null),
        "en",
        TranscriptKind.Human,
        [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);

    private static GistOutput Gist() => new(
        "A summary of the clip.",
        [new KeyPointOutput("one", 0, null), new KeyPointOutput("two", 200, null), new KeyPointOutput("three", 400, null)],
        "audience",
        []);

    /// <summary>A video whose captions arrive only when its gate is opened. The wait ends if the app is stopping.</summary>
    private ManualResetEventSlim Gated(string video, WinnowAppFactory? app = null)
    {
        app ??= _app;
        var gate = new ManualResetEventSlim(false);
        _gates[video + app.GetHashCode()] = gate;
        var content = Content();
        app.Captions.For(video, () =>
        {
            var stopping = app.Stopping;
            if (WaitHandle.WaitAny([gate.WaitHandle, stopping.WaitHandle], Wait) == 1)
            {
                throw new OperationCanceledException(stopping);
            }

            return CaptionResult.Success(content);
        });
        app.Llm.Returns(_ => Gist());
        return gate;
    }

    private Task<string> SubmitAsync(string video) => _browser.SubmitLinkAsync($"https://youtu.be/{video}", Ct).ItemIdAsync();

    private async Task<Item> WaitForAsync(string id, Func<Item, bool> condition, WinnowAppFactory? app = null)
    {
        var items = (app ?? _app).Services.GetRequiredService<IItemRepository>();
        var deadline = DateTime.UtcNow + Wait;
        while (DateTime.UtcNow < deadline)
        {
            var item = await items.GetAsync(id, Ct);
            if (item is not null && condition(item))
            {
                return item;
            }

            await Task.Delay(25, Ct);
        }

        var last = await items.GetAsync(id, Ct);
        throw new TimeoutException($"Item {id} never reached the expected state. Last seen: {last?.Status}, attempts {last?.Attempts}, failure {last?.FailureCode} {last?.FailureMessage}, next attempt {last?.NextAttemptAt}, lease {last?.LeaseOwner} until {last?.LeaseExpiresAt}.");
    }

    /// <summary>
    /// Moves the fake clock on until the item reaches a state. A worker that looked at the clock just before it moved may
    /// register its timer just after, so one advance can be missed; real clocks keep moving, so this only matters here.
    /// </summary>
    private async Task<Item> AdvanceUntilAsync(string id, Func<Item, bool> condition)
    {
        var items = _app.Services.GetRequiredService<IItemRepository>();
        var deadline = DateTime.UtcNow + Wait;
        while (DateTime.UtcNow < deadline)
        {
            var item = await items.GetAsync(id, Ct);
            if (item is not null && condition(item))
            {
                return item;
            }

            _app.Time.Advance(TimeSpan.FromMinutes(2));
            await Task.Delay(25, Ct);
        }

        throw new TimeoutException($"Item {id} never reached the expected state, however far the clock moved.");
    }

    private async Task<string> StatusAsync(string id) => (await _browser.GetItemAsync(id, Ct)).Status;

    private Task<HttpResponseMessage> RetryAsync(string id) => _browser.CallAsync(HttpMethod.Post, $"/items/{id}/retry", cancellationToken: Ct);

    private async Task<SseReader> FollowAsync()
    {
        var events = await SseReader.ConnectAsync(_browser, "/api/v1/events", Ct);
        Assert.Equal("ready", (await events.ReadAsync(Wait, Ct)).Name);
        return events;
    }

    [Fact]
    public async Task US2_S1_A_second_submission_is_accepted_while_the_first_runs_and_each_has_its_own_status()
    {
        var gateA = Gated(VideoA);
        var gateB = Gated(VideoB);

        var a = await SubmitAsync(VideoA);
        await WaitForAsync(a, i => i.Status == ItemStatus.FetchingCaptions);
        var b = await SubmitAsync(VideoB);
        await WaitForAsync(b, i => i.Status == ItemStatus.FetchingCaptions);

        Assert.NotEqual(a, b);
        Assert.Equal("fetching_captions", await StatusAsync(a));
        Assert.Equal("fetching_captions", await StatusAsync(b));

        gateB.Set();
        await WaitForAsync(b, i => i.Status == ItemStatus.Done);

        Assert.Equal("fetching_captions", await StatusAsync(a));
        Assert.Equal("done", await StatusAsync(b));
        gateA.Set();
        await WaitForAsync(a, i => i.Status == ItemStatus.Done);
    }

    [Fact]
    public async Task US2_S1_More_items_than_workers_wait_in_line_and_then_run()
    {
        _app.Dispose();
        Start(new WinnowAppFactory().WithSetting("Winnow:Workers", "1"));
        var gateA = Gated(VideoA);
        var gateB = Gated(VideoB);

        var a = await SubmitAsync(VideoA);
        await WaitForAsync(a, i => i.Status == ItemStatus.FetchingCaptions);
        var b = await SubmitAsync(VideoB);

        Assert.Equal("queued", await StatusAsync(b));
        gateA.Set();
        gateB.Set();
        await WaitForAsync(b, i => i.Status == ItemStatus.Done);
    }

    [Fact]
    public async Task US2_S2_Status_changes_for_both_items_arrive_on_the_event_stream()
    {
        var gateA = Gated(VideoA);
        var gateB = Gated(VideoB);
        using var events = await FollowAsync();

        var a = await SubmitAsync(VideoA);
        var b = await SubmitAsync(VideoB);
        gateA.Set();
        gateB.Set();

        var done = new HashSet<string>();
        while (done.Count < 2)
        {
            var message = await events.ReadUntilAsync(m => m.Name == "item", Wait, Ct);
            var item = JsonDocument.Parse(message.Data).RootElement;
            if (item.GetProperty("status").GetString() == "done")
            {
                done.Add(item.GetProperty("id").GetString()!);
            }
        }

        Assert.Equal(new[] { a, b }.Order(), done.Order());
    }

    [Theory]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("not a link")]
    [InlineData("https://www.youtube.com/@somechannel")]
    public async Task US2_S3_A_link_that_is_not_a_video_is_rejected_at_once_with_nothing_queued(string link)
    {
        var response = await _browser.SubmitLinkAsync(link, Ct);

        Assert.Equal((HttpStatusCode.BadRequest, "invalid_url"), (response.StatusCode, await response.ProblemCodeAsync(Ct)));
        Assert.Empty(await _app.Services.GetRequiredService<IItemRepository>().ListUnfinishedAsync(Ct));
        Assert.Empty(await _app.Services.GetRequiredService<IItemRepository>().ListNewestFirstAsync(null, 10, Ct));
    }

    [Fact]
    public async Task US2_S4_A_video_that_is_not_available_fails_with_a_reason_and_no_retry_button()
    {
        _app.Captions.For(VideoA, CaptionResult.Failed(FailureCode.VideoUnavailable, "This video is private or has been removed."));

        var id = await SubmitAsync(VideoA);
        await WaitForAsync(id, i => i.Status == ItemStatus.Failed);

        var item = await _browser.GetItemAsync(id, Ct);
        Assert.Equal("failed", item.Status);
        Assert.Equal(("This video is private or has been removed.", false), (item.Failure!.Message, item.Failure.Retryable));
        Assert.Empty(_app.Llm.Requests);
    }

    [Fact]
    public async Task US2_S5_A_video_without_captions_fails_with_a_reason_and_no_gist()
    {
        _app.Captions.For(VideoA, CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));

        var id = await SubmitAsync(VideoA);
        await WaitForAsync(id, i => i.Status == ItemStatus.Failed);

        Assert.Contains("no captions", (await _browser.GetItemAsync(id, Ct)).Failure!.Message);
        Assert.Null(await _app.Services.GetRequiredService<IItemRepository>().GetGistAsync(id, Ct));
    }

    [Fact]
    public async Task US2_S5_A_video_without_captions_still_shows_its_thumbnail_everywhere()
    {
        _app.Captions.For(VideoA, CaptionResult.Failed(FailureCode.NoCaptions, "no captions"));
        var id = await SubmitAsync(VideoA);
        await WaitForAsync(id, i => i.Status == ItemStatus.Failed);

        const string Thumbnail = $"https://i.ytimg.com/vi/{VideoA}/mqdefault.jpg";
        Assert.Equal(Thumbnail, Assert.Single(await _browser.GetLibraryAsync(Ct)).Video.ThumbnailUrl);
        Assert.Equal(Thumbnail, (await _browser.GetItemAsync(id, Ct)).Video.ThumbnailUrl);
    }

    [Fact]
    public async Task US2_A_temporary_failure_is_retried_by_itself_and_only_then_shown_with_a_retry_button()
    {
        var attempts = 0;
        _app.Captions.For(VideoA, () =>
        {
            Interlocked.Increment(ref attempts);
            return CaptionResult.Failed(FailureCode.YouTubeBlocked, "YouTube refused the request.");
        });

        var id = await SubmitAsync(VideoA);
        await WaitForAsync(id, i => i.Status == ItemStatus.Queued && i.Attempts == 1);
        Assert.Equal("queued", await StatusAsync(id));

        await AdvanceUntilAsync(id, i => i.Status == ItemStatus.Queued && i.Attempts == 2);
        await AdvanceUntilAsync(id, i => i.Status == ItemStatus.Failed);

        var failure = (await _browser.GetItemAsync(id, Ct)).Failure!;
        Assert.Equal(3, attempts);
        Assert.Equal(("YouTube refused the request.", true), (failure.Message, failure.Retryable));
    }

    [Fact]
    public async Task US2_S6_Retry_processes_a_failed_item_again_from_the_start_and_wakes_a_worker_at_once()
    {
        var healthy = false;
        var content = Content();
        _app.Captions.For(VideoA, () => healthy ? CaptionResult.Success(content) : CaptionResult.Failed(FailureCode.ProviderUnavailable, "The service is down."));
        _app.Llm.Returns(_ => Gist());
        var id = await SubmitAsync(VideoA);
        await AdvanceUntilAsync(id, i => i.Status == ItemStatus.Failed);

        healthy = true;
        var response = await RetryAsync(id);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var done = await WaitForAsync(id, i => i.Status == ItemStatus.Done); // no clock change: the signal woke a worker
        Assert.Equal(0, done.Attempts);
        Assert.Null(done.FailureCode);
    }

    [Fact]
    public async Task US2_Retry_of_an_item_that_has_not_failed_is_a_conflict_and_of_an_unknown_one_a_404()
    {
        var gate = Gated(VideoA);
        var id = await SubmitAsync(VideoA);
        await WaitForAsync(id, i => i.Status == ItemStatus.FetchingCaptions);

        Assert.Equal(HttpStatusCode.Conflict, (await RetryAsync(id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RetryAsync("nope")).StatusCode);
        gate.Set();
    }

    [Fact]
    public async Task US2_S7_Items_in_progress_continue_after_a_restart_without_being_resubmitted()
    {
        var shared = Path.Combine(Path.GetTempPath(), "winnow-restart-" + Guid.NewGuid().ToString("N"));
        try
        {
            _app.Dispose();
            Start(new WinnowAppFactory().WithSetting("Winnow:DataDirectory", shared));
            var first = _app;
            Gated(VideoA);
            Gated(VideoC);
            var a = await SubmitAsync(VideoA);
            var b = await SubmitAsync(VideoC);
            await WaitForAsync(a, i => i.Status == ItemStatus.FetchingCaptions);
            await WaitForAsync(b, i => i.Status == ItemStatus.FetchingCaptions);

            // "Restart": stop the first instance mid-way, start another on the same database.
            first.Dispose();
            var second = new WinnowAppFactory().WithSetting("Winnow:DataDirectory", shared);
            var gate = Gated(VideoA, second);
            second.Captions.For(VideoC, CaptionResult.Success(Content()));
            second.Llm.Returns(_ => Gist());
            Start(second);

            // A page that connects again first follows the changes and then reads what is unfinished.
            using var events = await FollowAsync();
            Assert.NotEqual("done", await StatusAsync(a));
            gate.Set();
            await events.ReadUntilAsync(m => m.Name == "item" && m.Data.Contains(a) && m.Data.Contains("\"done\""), Wait, Ct);

            var items = second.Services.GetRequiredService<IItemRepository>();
            await WaitForAsync(a, i => i.Status == ItemStatus.Done, second);
            await WaitForAsync(b, i => i.Status == ItemStatus.Done, second);
            Assert.Equal(2, (await items.ListNewestFirstAsync(null, 10, Ct)).Count);
            Assert.Equal(0, (await items.GetAsync(a, Ct))!.Attempts);
        }
        finally
        {
            if (Directory.Exists(shared))
            {
                Directory.Delete(shared, recursive: true);
            }
        }
    }
}
