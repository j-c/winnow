using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;
using Winnow.Web.Api.Contracts;
using TranscriptSegment = Winnow.Core.Transcripts.TranscriptSegment;

namespace Winnow.Web.Tests.Stories;

/// <summary>
/// User story 3: the library, duplicates and delete (spec US3 scenarios S1–S5).
/// How a page shows it is tested in a browser (Winnow.E2E.Tests/Interface/US1_LibraryTests.cs).
/// </summary>
public sealed class US3_LibraryTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;
    private readonly ManualResetEventSlim _gate = new(false);
    private int _counter;

    public US3_LibraryTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _gate.Set();
        _browser.Dispose();
        _app.Dispose();
    }

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CaptionContent Content(string title, string channel) => new(
        new VideoDetails(title, channel, "https://www.youtube.com/@chan", 754, "https://i.ytimg.com/vi/x/hq.jpg", new DateOnly(2026, 3, 4)),
        "en",
        TranscriptKind.Human,
        [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);

    private static GistOutput Gist() => new(
        "A summary.",
        [new KeyPointOutput("one", 0, null), new KeyPointOutput("two", 200, null), new KeyPointOutput("three", 400, null)],
        "audience",
        []);

    private async Task<string> ProcessAsync(string video, string title, string channel = "A Channel", string verdict = "watch", bool gated = false)
    {
        var content = Content(title, channel);
        _app.Captions.For(video, () =>
        {
            if (gated)
            {
                _gate.Wait(Wait);
            }

            return CaptionResult.Success(content);
        });
        _app.Llm.Returns(Gist()).ReturnsVerdict(verdict, "reason", jumpTo: verdict == "skim" ? ["K3"] : []);
        var id = await _browser.SubmitLinkAsync($"https://youtu.be/{video}", Ct).ItemIdAsync();
        if (!gated)
        {
            await WaitUntilAsync(id, ItemStatus.Done);
        }

        return id;
    }

    private async Task WaitUntilAsync(string id, ItemStatus status)
    {
        var items = _app.Services.GetRequiredService<IItemRepository>();
        var deadline = DateTime.UtcNow + Wait;
        while (DateTime.UtcNow < deadline)
        {
            if ((await items.GetAsync(id, Ct))?.Status == status)
            {
                return;
            }

            await Task.Delay(25, Ct);
        }

        throw new TimeoutException($"Item {id} never became {status}.");
    }

    private async Task SeedDoneAsync(int count)
    {
        await _app.SeedDoneItemsAsync(count, _counter + 1, Ct);
        _counter += count;
    }

    private async Task<ItemPage> PageAsync(string? cursor = null) =>
        (await _browser.GetFromJsonAsync<ItemPage>("/api/v1/items" + (cursor is null ? "" : "?cursor=" + Uri.EscapeDataString(cursor)), Ct))!;

    [Fact]
    public async Task US3_S1_The_library_lists_gists_newest_first_with_title_channel_thumbnail_duration_and_verdict()
    {
        await ProcessAsync("aaaaaaaaaaa", "First video", "Channel One", "watch");
        await ProcessAsync("bbbbbbbbbbb", "Second video", "Channel Two", "skip");

        var library = await _browser.GetLibraryAsync(Ct);

        Assert.Equal(
            [("Second video", "Channel Two", "skip"), ("First video", "Channel One", "watch")],
            library.Select(i => (i.Video.Title!, i.Video.ChannelName!, i.Verdict!)));
        Assert.All(library, i => Assert.Equal((754, "https://i.ytimg.com/vi/x/hq.jpg"), (i.Video.DurationSeconds!.Value, i.Video.ThumbnailUrl!)));
    }

    [Fact]
    public async Task US3_S1_Failed_items_are_in_the_library_with_their_reason()
    {
        _app.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        var id = await _browser.SubmitLinkAsync("https://youtu.be/fffffffffff", Ct).ItemIdAsync();
        await WaitUntilAsync(id, ItemStatus.Failed);

        var item = Assert.Single(await _browser.GetLibraryAsync(Ct));

        Assert.Equal((id, "This video has no captions in its own language."), (item.Id, item.Failure!.Message));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=aaaaaaaaaaa&t=30s")]
    [InlineData("https://youtu.be/aaaaaaaaaaa?si=xyz")]
    [InlineData("https://m.youtube.com/shorts/aaaaaaaaaaa")]
    public async Task US3_S2_Resubmitting_a_finished_video_in_any_form_shows_the_existing_gist_and_starts_nothing(string link)
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "First video");
        var calls = _app.Llm.Requests.Count;
        var fetches = _app.Captions.Fetched.Count;

        var again = await _browser.SubmitLinkAsync(link, Ct).ItemIdAsync();

        Assert.Equal(id, again);
        await Task.Delay(300, Ct);
        Assert.Equal(calls, _app.Llm.Requests.Count);
        Assert.Equal(fetches, _app.Captions.Fetched.Count);
        Assert.Single(await _app.Services.GetRequiredService<IItemRepository>().ListNewestFirstAsync(null, 10, Ct));
    }

    [Fact]
    public async Task US3_S3_A_video_still_in_progress_shows_the_existing_item_rather_than_a_duplicate()
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "Slow video", gated: true);
        await WaitUntilAsync(id, ItemStatus.FetchingCaptions);
        for (var tries = 0; _app.Captions.Fetched.Count == 0 && tries < 600; tries++)
        {
            await Task.Delay(25, Ct); // the item has this status a moment before its captions are asked for
        }

        var again = await _browser.SubmitLinkAsync("https://www.youtube.com/watch?v=aaaaaaaaaaa", Ct).ItemIdAsync();

        Assert.Equal(id, again);
        Assert.Single(await _app.Services.GetRequiredService<IItemRepository>().ListNewestFirstAsync(null, 10, Ct));
        Assert.Single(_app.Captions.Fetched);
    }

    [Fact]
    public async Task US3_S4_Delete_removes_the_gist_and_the_video_can_be_submitted_again()
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "Doomed video");

        var response = await DeleteAsync(id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await _browser.GetLibraryAsync(Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.GetAsync($"/api/v1/items/{id}", Ct)).StatusCode);
        var repository = _app.Services.GetRequiredService<IItemRepository>();
        Assert.Null(await repository.GetGistAsync(id, Ct));
        Assert.Null(await repository.GetTranscriptAsync(id, Ct));

        _app.Llm.Returns(Gist());
        var fetchesBefore = _app.Captions.Fetched.Count;
        var again = await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct).ItemIdAsync();
        await WaitUntilAsync(again, ItemStatus.Done);
        Assert.NotEqual(id, again);
        Assert.Equal(fetchesBefore + 1, _app.Captions.Fetched.Count);
    }

    [Fact]
    public async Task US3_S4_Deleting_an_unknown_item_is_a_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await DeleteAsync("nope")).StatusCode);

    [Fact]
    public async Task US3_S4_Deleting_an_item_in_progress_stops_it_and_nothing_comes_back()
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "Slow video", gated: true);
        await WaitUntilAsync(id, ItemStatus.FetchingCaptions);

        await DeleteAsync(id);
        _gate.Set();
        await Task.Delay(500, Ct);

        var repository = _app.Services.GetRequiredService<IItemRepository>();
        Assert.Null(await repository.GetAsync(id, Ct));
        Assert.Null(await repository.GetGistAsync(id, Ct));
        Assert.Empty(await _browser.GetLibraryAsync(Ct));
    }

    [Fact]
    public async Task US3_S5_Older_gists_are_read_a_page_at_a_time()
    {
        await SeedDoneAsync(45);

        var first = await PageAsync();
        var second = await PageAsync(first.NextCursor);
        var third = await PageAsync(second.NextCursor);

        Assert.Equal((20, 20, 5), (first.Items.Count, second.Items.Count, third.Items.Count));
        Assert.Null(third.NextCursor);
        var all = first.Items.Concat(second.Items).Concat(third.Items).Select(i => i.Video.Title!).ToList();
        Assert.Equal(45, all.Distinct().Count());
        Assert.Equal(all.OrderByDescending(t => t, StringComparer.Ordinal), all); // newest first: seeded in increasing order
    }

    [Fact]
    public async Task US3_S5_A_new_item_arriving_while_scrolling_does_not_shift_or_repeat_pages()
    {
        await SeedDoneAsync(25);
        var first = await PageAsync();

        await SeedDoneAsync(3);
        var second = await PageAsync(first.NextCursor);

        Assert.Equal(5, second.Items.Count);
        Assert.Empty(second.Items.Select(i => i.Id).Intersect(first.Items.Select(i => i.Id)));
    }

    [Theory]
    [InlineData("/api/v1/items?cursor=not-a-cursor")]
    [InlineData("/api/v1/items?cursor=")]
    public async Task US3_S5_A_bad_cursor_is_rejected(string url)
    {
        var response = await _browser.GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private Task<HttpResponseMessage> DeleteAsync(string id) => _browser.CallAsync(HttpMethod.Delete, $"/items/{id}", cancellationToken: Ct);
}
