using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.Processing;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests.Events;

/// <summary>Live changes as data (specs/004-interface-rearchitecture/contracts/api.md, "Live changes").</summary>
public sealed class LiveEventsTests : IDisposable
{
    private const string Stream = "/api/v1/events";
    private const string Video = "aaaaaaaaaaa";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    // One worker: these tests watch an item wait in line behind one that is held, which two workers would not do.
    private readonly WinnowAppFactory _app = new WinnowAppFactory().WithSetting("Winnow:Workers", "1").WithSetting("Winnow:EventHeartbeatSeconds", "7");
    private readonly HttpClient _client;
    private readonly ManualResetEventSlim _gate = new(false);

    public LiveEventsTests() => _client = _app.CreateBrowser();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _gate.Set();
        _client.Dispose();
        _app.Dispose();
    }

    private static JsonElement Data(SseMessage message) => JsonDocument.Parse(message.Data).RootElement;

    /// <summary>Opens the stream and reads its first message, so that the subscription is there.</summary>
    private async Task<SseReader> OpenAsync()
    {
        var events = await SseReader.ConnectAsync(_client, Stream, Ct);
        Assert.Equal("ready", (await events.ReadAsync(Wait, Ct)).Name);
        return events;
    }

    private async Task<string> SubmitAsync(string video = Video)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/items", new { url = $"https://youtu.be/{video}" }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("item").GetProperty("id").GetString()!;
    }

    private void ScriptProcessing(bool gated)
    {
        var content = new CaptionContent(
            new VideoDetails("Clip", "Chan", null, 600, null, null), "en", TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);
        _app.Captions.For(Video, () =>
        {
            if (gated)
            {
                _gate.Wait(Wait);
            }

            return CaptionResult.Success(content);
        });
        _app.Llm.Returns(new GistOutput("A summary.", [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "audience", []));
    }

    private Task<SseMessage> ItemAsync(SseReader events, string id, Func<JsonElement, bool> matches) =>
        events.ReadUntilAsync(m => m.Name == "item" && Data(m) is var item && item.GetProperty("id").GetString() == id && matches(item), Wait, Ct);

    [Fact]
    public async Task The_first_event_says_that_from_now_on_nothing_is_missed()
    {
        using var events = await SseReader.ConnectAsync(_client, Stream, Ct);

        var first = await events.ReadAsync(Wait, Ct);

        Assert.Equal("ready", first.Name);
        Assert.Equal(7, Data(first).GetProperty("heartbeatSeconds").GetInt32());
        Assert.False(string.IsNullOrEmpty(Data(first).GetProperty("interfaceVersion").GetString()));
        using var second = await SseReader.ConnectAsync(_client, Stream, Ct);
        Assert.Equal(first.Data, (await second.ReadAsync(Wait, Ct)).Data);
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData("0", 0)]
    [InlineData("20", 20)]
    public async Task The_first_event_says_after_how_many_seconds_a_video_counts_as_watched(string? setting, int expected)
    {
        using var app = setting is null ? new WinnowAppFactory() : new WinnowAppFactory().WithSetting("Winnow:WatchedAfterSeconds", setting);
        using var client = app.CreateBrowser();
        using var events = await SseReader.ConnectAsync(client, Stream, Ct);

        Assert.Equal(expected, Data(await events.ReadAsync(Wait, Ct)).GetProperty("watchedAfterSeconds").GetInt32());
    }

    [Fact]
    public async Task Nothing_that_changes_after_ready_is_missed()
    {
        var id = await _app.SeedGistAsync(Video, additions: [], cancellationToken: Ct);
        var hub = _app.Services.GetRequiredService<IItemEvents>();

        for (var i = 0; i < 20; i++)
        {
            using var events = await OpenAsync();
            hub.Publish(new ItemChange(id, ItemChangeKind.Updated)); // at the very moment that "ready" was read

            Assert.Equal("item", (await events.ReadAsync(Wait, Ct)).Name);
        }
    }

    [Fact]
    public async Task There_is_no_snapshot_of_what_was_before()
    {
        ScriptProcessing(gated: true);
        await _app.SeedGistAsync("bbbbbbbbbbb", cancellationToken: Ct);
        var id = await SubmitAsync();
        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.FetchingCaptions, Ct);

        using var events = await OpenAsync();

        await Assert.ThrowsAsync<TimeoutException>(() => events.ReadAsync(TimeSpan.FromMilliseconds(500), Ct));
    }

    [Fact]
    public async Task Each_change_of_status_arrives_in_order_with_the_row_of_the_library()
    {
        ScriptProcessing(gated: true);
        using var events = await OpenAsync();
        var id = await SubmitAsync();

        // Hold the captions until the stream has shown that they are being read, so that this status cannot be skipped.
        var statuses = new List<string>();
        var last = default(JsonElement);
        while (statuses.LastOrDefault() != "done")
        {
            last = Data(await ItemAsync(events, id, _ => true));
            statuses.Add(last.GetProperty("status").GetString()!);
            if (statuses[^1] == "fetching_captions")
            {
                _gate.Set();
            }
        }

        string[] order = ["queued", "fetching_captions", "summarising", "done"];
        Assert.Equal(statuses.OrderBy(s => Array.IndexOf(order, s)), statuses);
        Assert.Contains("fetching_captions", statuses);
        var row = (await _client.GetFromJsonAsync<JsonElement>("/api/v1/items", Ct)).GetProperty("items")[0];
        Assert.Equal(row.EnumerateObject().Select(p => p.Name), last.EnumerateObject().Select(p => p.Name));
        Assert.Equal(row.GetProperty("video").GetRawText(), last.GetProperty("video").GetRawText());
    }

    [Fact]
    public async Task A_new_suggestion_arrives_with_the_row()
    {
        var id = await _app.SeedGistAsync(Video, additions: [], verdict: "watch", cancellationToken: Ct);
        using var events = await OpenAsync();
        _app.Llm.ReturnsVerdict("skip", closeCall: true);

        await _client.PostAsync($"/api/v1/items/{id}/suggestion", null, Ct);

        var row = Data(await ItemAsync(events, id, i => i.GetProperty("verdict").GetString() == "skip"));
        Assert.True(row.GetProperty("closeCall").GetBoolean());
    }

    [Fact]
    public async Task Making_a_gist_again_is_told_when_it_is_asked_for_and_when_it_is_done_or_has_failed()
    {
        var id = await _app.SeedGistAsync(Video, additions: [], verdict: "watch", cancellationToken: Ct);
        using var events = await OpenAsync();
        ScriptProcessing(gated: false);
        _app.Llm.ReturnsVerdict("skip").ReturnsTagsAfter(_gate, "baking");

        await _client.PostAsync($"/api/v1/items/{id}/reprocess", null, Ct);
        var row = Data(await events.ReadAsync(Wait, Ct));
        Assert.Equal((id, "done", "watch"), (row.GetProperty("id").GetString(), row.GetProperty("status").GetString(), row.GetProperty("verdict").GetString()));
        _gate.Set();
        Assert.Equal("skip", Data(await events.ReadAsync(Wait, Ct)).GetProperty("verdict").GetString());

        _app.Llm.Fails(Winnow.Core.Llm.LlmErrorKind.InvalidOutput).Fails(Winnow.Core.Llm.LlmErrorKind.InvalidOutput).Fails(Winnow.Core.Llm.LlmErrorKind.InvalidOutput);
        await _client.PostAsync($"/api/v1/items/{id}/reprocess", null, Ct);
        Assert.Equal("item", (await events.ReadAsync(Wait, Ct)).Name);
        await _app.WaitForFailedReprocessingAsync(id, Ct);
        await events.ReadUntilAsync(m => m.Name == "item", Wait, Ct);
        Assert.Equal("failed", (await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct)).GetProperty("gist").GetProperty("reprocessState").GetString());
    }

    [Fact]
    public async Task Ratings_and_the_watched_mark_arrive_and_so_does_deleting()
    {
        var id = await _app.SeedGistAsync(Video, additions: [], cancellationToken: Ct);
        using var events = await OpenAsync();

        await _client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skim" }, Ct);
        Assert.Equal("skim", Data(await events.ReadAsync(Wait, Ct)).GetProperty("ownersVerdict").GetString());
        await _client.PutAsync($"/api/v1/items/{id}/watched", null, Ct);
        Assert.True(Data(await events.ReadAsync(Wait, Ct)).GetProperty("watched").GetBoolean());
        await _client.DeleteAsync($"/api/v1/items/{id}/rating", Ct);
        Assert.Equal(JsonValueKind.Null, Data(await events.ReadAsync(Wait, Ct)).GetProperty("ownersVerdict").ValueKind);

        await _client.DeleteAsync($"/api/v1/items/{id}", Ct);
        var deleted = await events.ReadAsync(Wait, Ct);
        Assert.Equal(("deleted", id), (deleted.Name, Data(deleted).GetProperty("id").GetString()));
    }

    [Fact]
    public async Task A_change_of_an_item_that_is_gone_by_now_says_nothing()
    {
        using var events = await OpenAsync();

        _app.Services.GetRequiredService<IItemEvents>().Publish(new ItemChange("01JD0000000000000000000000", ItemChangeKind.Updated));

        await Assert.ThrowsAsync<TimeoutException>(() => events.ReadAsync(TimeSpan.FromMilliseconds(500), Ct));
    }

    [Fact]
    public async Task A_check_is_followed_from_its_start_to_null()
    {
        for (var i = 0; i < 2; i++)
        {
            var id = await _app.SeedGistAsync($"video{i:000000}", additions: [], cancellationToken: Ct);
            await _client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skip" }, Ct);
        }

        using var events = await OpenAsync();
        _app.Llm.ReturnsVerdictAfter(_gate, "skip", "Slow.");
        await _client.PostAsync("/api/v1/taste/check", null, Ct);

        var states = new List<(int Done, int Total)?>();
        do
        {
            var running = Data(await events.ReadUntilAsync(m => m.Name == "check", Wait, Ct)).GetProperty("running");
            states.Add(running.ValueKind == JsonValueKind.Null ? null : (running.GetProperty("done").GetInt32(), running.GetProperty("total").GetInt32()));
            if (states[^1] is not null)
            {
                Assert.Equal(JsonValueKind.String, running.GetProperty("startedAt").ValueKind);
            }

            _gate.Set();
        }
        while (states[^1] is not null);

        Assert.Equal((0, 2), states[0]);
        Assert.Equal(states.Where(s => s is not null).OrderBy(s => s!.Value.Done), states.Where(s => s is not null));
        Assert.Equal(JsonValueKind.Object, (await _client.GetFromJsonAsync<JsonElement>("/api/v1/taste/check", Ct)).GetProperty("latest").ValueKind);
    }

    [Fact]
    public async Task Alive_comes_every_configured_interval_on_the_clock()
    {
        using var events = await OpenAsync();

        _app.Time.Advance(TimeSpan.FromSeconds(6));
        await Assert.ThrowsAsync<TimeoutException>(() => events.ReadAsync(TimeSpan.FromMilliseconds(400), Ct));

        Assert.Equal("{}", (await AdvanceUntilAliveAsync(events, TimeSpan.FromSeconds(1))).Data);
        await AdvanceUntilAliveAsync(events, TimeSpan.FromSeconds(7));
    }

    [Fact]
    public async Task Every_open_stream_gets_the_changes()
    {
        var id = await _app.SeedGistAsync(Video, additions: [], cancellationToken: Ct);
        using var a = await OpenAsync();
        using var b = await OpenAsync();

        await _client.PutAsync($"/api/v1/items/{id}/watched", null, Ct);

        await ItemAsync(a, id, i => i.GetProperty("watched").GetBoolean());
        await ItemAsync(b, id, i => i.GetProperty("watched").GetBoolean());
    }

    [Fact]
    public async Task The_stream_has_the_headers_that_keep_proxies_from_buffering_it()
    {
        using var events = await SseReader.ConnectAsync(_client, Stream, Ct);

        Assert.Equal("text/event-stream", events.Response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", events.Response.Headers.CacheControl?.ToString());
        Assert.Equal("no", events.Response.Headers.GetValues("X-Accel-Buffering").Single());
    }

    [Fact]
    public async Task Closing_the_stream_releases_the_subscription_and_logs_no_error()
    {
        var hub = Assert.IsType<InProcessItemEvents>(_app.Services.GetRequiredService<IItemEvents>());
        var events = await OpenAsync();
        await UntilAsync(() => hub.SubscriberCount == 1);

        events.Dispose();

        await UntilAsync(() => hub.SubscriberCount == 0);
        Assert.DoesNotContain(_app.Logs.Entries, e => e.StartsWith("Error", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_stream_requires_a_session()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var browser = app.CreateBrowser();

        var refused = await browser.GetAsync(Stream, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        await browser.LoginAsync();
        using var events = await SseReader.ConnectAsync(browser, Stream, Ct);
        Assert.Equal("ready", (await events.ReadAsync(Wait, Ct)).Name);
    }

    private async Task<SseMessage> AdvanceUntilAliveAsync(SseReader events, TimeSpan step)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (DateTime.UtcNow < deadline)
        {
            _app.Time.Advance(step);
            try
            {
                return await events.ReadUntilAsync(m => m.Name == "alive", TimeSpan.FromMilliseconds(100), Ct);
            }
            catch (TimeoutException)
            {
                // The server had not started its timer yet: advance again.
            }
        }

        throw new TimeoutException("The stream never said that it is alive.");
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition was never met.");
            await Task.Delay(20, Ct);
        }
    }
}
