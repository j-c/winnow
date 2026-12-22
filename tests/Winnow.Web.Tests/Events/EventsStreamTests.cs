using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.Processing;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Events;

public sealed partial class EventsStreamTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);
    // One worker: these tests watch an item wait in line behind one that is held, which two workers would not do.
    private readonly WinnowAppFactory _app = new WinnowAppFactory().WithSetting("Winnow:Workers", "1");
    private readonly HttpClient _browser;
    private readonly ManualResetEventSlim _gate = new(false);

    public EventsStreamTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _gate.Set();
        _browser.Dispose();
        _app.Dispose();
    }

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private CaptionContent Content() => new(
        new VideoDetails("Clip", "Chan", null, 600, null, null),
        "en",
        TranscriptKind.Human,
        [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);

    private void ScriptProcessing(string videoId, bool gated)
    {
        var content = Content();
        _app.Captions.For(videoId, () =>
        {
            if (gated)
            {
                _gate.Wait(Wait);
            }

            return CaptionResult.Success(content);
        });
        _app.Llm.Returns(new GistOutput(
            "A summary.",
            [new KeyPointOutput("one", 0, null), new KeyPointOutput("two", 200, null), new KeyPointOutput("three", 400, null)],
            "audience",
            []));
    }

    private static string Status(SseMessage message) => StatusAttribute().Match(message.Data).Groups[1].Value;

    [Fact]
    public async Task On_connect_the_current_state_of_every_unfinished_item_is_sent()
    {
        ScriptProcessing("aaaaaaaaaaa", gated: true);
        _app.Captions.For("bbbbbbbbbbb", () => CaptionResult.Success(Content()));
        var first = (await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct)).ItemIdFromRedirect();
        var second = (await _browser.SubmitLinkAsync("https://youtu.be/bbbbbbbbbbb", Ct)).ItemIdFromRedirect();

        using var events = await SseReader.ConnectAsync(_browser, "/events", Ct);
        var seen = new Dictionary<string, string>();
        while (seen.Count < 2)
        {
            var message = await events.ReadUntilAsync(m => m.Name is not null, Wait, Ct);
            seen[message.Name!] = Status(message);
        }

        Assert.Equal("fetchingcaptions", seen[$"item-{first}"]);
        Assert.Equal("queued", seen[$"item-{second}"]);
    }

    [Theory]
    [InlineData("/events?item=", true)]
    [InlineData("/events?view=rows&item=", false)]
    public async Task An_item_the_page_is_waiting_for_is_in_the_snapshot_even_when_it_has_finished(string stream, bool closes)
    {
        ScriptProcessing("aaaaaaaaaaa", gated: false);
        var id = (await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct)).ItemIdFromRedirect();
        while (!(await _browser.GetStringAsync($"/items/{id}", Ct)).Contains("data-status=\"done\"", StringComparison.Ordinal))
        {
            await Task.Delay(20, Ct);
        }

        using var events = await SseReader.ConnectAsync(_browser, stream + id + "&item=unknown", Ct);
        var message = await events.ReadUntilAsync(m => m.Name is not null, Wait, Ct);

        Assert.Equal($"item-{id}", message.Name);
        Assert.Equal("done", Status(message));
        if (closes)
        {
            Assert.Equal("finished", (await events.ReadUntilAsync(m => m.Name is not null, Wait, Ct)).Name);
        }
    }

    [Fact]
    public async Task The_stream_of_a_gist_page_stays_open_until_its_new_suggestion_is_there()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], reason: "The old reason.", cancellationToken: Ct);
        using var making = new ManualResetEventSlim(false);
        _app.Llm.ReturnsVerdictAfter(making, "skip", "The new reason.");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/items/{id}/suggestion") { Headers = { { "RequestVerificationToken", await _browser.GetTokenAsync("/", Ct) } } };
        await _browser.SendAsync(request, Ct);

        using var events = await SseReader.ConnectAsync(_browser, $"/events?item={id}", Ct);
        var pending = await events.ReadUntilAsync(m => m.Name is not null, Wait, Ct);
        Assert.Contains("Making a new suggestion…", pending.Data);
        Assert.Contains("The old reason.", pending.Data);
        making.Set();

        var next = await events.ReadUntilAsync(m => m.Name == "finished" || m.Data.Contains("The new reason."), Wait, Ct);
        Assert.Equal($"item-{id}", next.Name);
        Assert.Equal("finished", (await events.ReadUntilAsync(m => m.Name is not null, Wait, Ct)).Name);
    }

    [Fact]
    public async Task Finished_items_are_not_in_the_snapshot()
    {
        ScriptProcessing("aaaaaaaaaaa", gated: false);
        var id = (await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct)).ItemIdFromRedirect();
        await WaitUntilAsync(async () => (await _app.Services.GetRequiredService<IItemRepository>().GetAsync(id, Ct))?.Status == ItemStatus.Done);

        using var events = await SseReader.ConnectAsync(_browser, "/events", Ct);

        var first = await events.ReadAsync(Wait, Ct);
        Assert.Equal("connected", first.Comment);
        await Assert.ThrowsAsync<TimeoutException>(() => events.ReadUntilAsync(m => m.Name is not null, TimeSpan.FromMilliseconds(500), Ct));
    }

    [Fact]
    public async Task Each_state_change_arrives_in_order_and_ends_with_done()
    {
        ScriptProcessing("aaaaaaaaaaa", gated: true);
        using var events = await SseReader.ConnectAsync(_browser, "/events", Ct);
        await events.ReadAsync(Wait, Ct);
        var id = (await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct)).ItemIdFromRedirect();

        // Hold the captions until the stream has shown "fetchingcaptions", so that state cannot be skipped.
        var statuses = new List<string>();
        while (statuses.LastOrDefault() != "done")
        {
            statuses.Add(Status(await events.ReadUntilAsync(m => m.Name == $"item-{id}", Wait, Ct)));
            if (statuses[^1] == "fetchingcaptions")
            {
                _gate.Set();
            }
        }

        string[] order = ["queued", "fetchingcaptions", "summarising", "done"];
        Assert.Equal(statuses.OrderBy(s => Array.IndexOf(order, s)), statuses);
        Assert.Contains("fetchingcaptions", statuses);
    }

    [Fact]
    public async Task Every_open_stream_gets_the_changes()
    {
        ScriptProcessing("aaaaaaaaaaa", gated: false);
        using var a = await SseReader.ConnectAsync(_browser, "/events", Ct);
        using var b = await SseReader.ConnectAsync(_browser, "/events", Ct);
        await a.ReadAsync(Wait, Ct);
        await b.ReadAsync(Wait, Ct);

        var id = (await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct)).ItemIdFromRedirect();

        Assert.Contains("A summary.", (await a.ReadUntilAsync(m => m.Name == $"item-{id}" && m.Data.Contains("A summary."), Wait, Ct)).Data);
        Assert.Contains("A summary.", (await b.ReadUntilAsync(m => m.Name == $"item-{id}" && m.Data.Contains("A summary."), Wait, Ct)).Data);
    }

    [Fact]
    public async Task A_heartbeat_comment_arrives_every_configured_interval_on_the_clock()
    {
        _app.WithSetting("Winnow:EventHeartbeatSeconds", "15");
        using var events = await SseReader.ConnectAsync(_browser, "/events", Ct);
        await events.ReadAsync(Wait, Ct); // "connected"

        _app.Time.Advance(TimeSpan.FromSeconds(14));
        await Assert.ThrowsAsync<TimeoutException>(() => events.ReadAsync(TimeSpan.FromMilliseconds(400), Ct));
        var beat = await AdvanceUntilAsync(events, TimeSpan.FromSeconds(1));

        Assert.Equal("keep-alive", beat.Comment);
        var second = await AdvanceUntilAsync(events, TimeSpan.FromSeconds(15));
        Assert.Equal("keep-alive", second.Comment);
    }

    [Fact]
    public async Task The_stream_has_the_headers_that_keep_proxies_from_buffering_it()
    {
        using var events = await SseReader.ConnectAsync(_browser, "/events", Ct);

        Assert.Equal("text/event-stream", events.Response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-cache", events.Response.Headers.CacheControl?.ToString());
        Assert.Equal("no", events.Response.Headers.GetValues("X-Accel-Buffering").Single());
    }

    [Fact]
    public async Task Closing_the_stream_releases_the_subscription()
    {
        var events = _app.Services.GetRequiredService<IItemEvents>();
        var hub = Assert.IsType<InProcessItemEvents>(events);
        var reader = await SseReader.ConnectAsync(_browser, "/events", Ct);
        await reader.ReadAsync(Wait, Ct);
        await WaitUntilAsync(() => Task.FromResult(hub.SubscriberCount == 1));

        reader.Dispose();

        await WaitUntilAsync(() => Task.FromResult(hub.SubscriberCount == 0));
    }

    [Fact]
    public async Task Event_data_is_a_complete_html_fragment_spread_over_data_lines()
    {
        ScriptProcessing("aaaaaaaaaaa", gated: true);
        var id = (await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct)).ItemIdFromRedirect();
        using var events = await SseReader.ConnectAsync(_browser, "/events", Ct);

        var message = await events.ReadUntilAsync(m => m.Name == $"item-{id}", Wait, Ct);

        Assert.StartsWith("<article", message.Data);
        Assert.EndsWith("</article>", message.Data.TrimEnd());
    }

    private async Task<SseMessage> AdvanceUntilAsync(SseReader events, TimeSpan step)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (DateTime.UtcNow < deadline)
        {
            _app.Time.Advance(step);
            try
            {
                return await events.ReadUntilAsync(m => m.Comment == "keep-alive", TimeSpan.FromMilliseconds(100), Ct);
            }
            catch (TimeoutException)
            {
                // The server had not started its timer yet: advance again.
            }
        }

        throw new TimeoutException("No heartbeat arrived.");
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition was never met.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    [GeneratedRegex("data-status=\"([a-z]+)\"")]
    private static partial Regex StatusAttribute();
}
