using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;
using Winnow.Web.Api.Contracts;
using Gist = Winnow.Core.Gists.Gist;
using Transcript = Winnow.Core.Transcripts.Transcript;
using TranscriptSegment = Winnow.Core.Transcripts.TranscriptSegment;

namespace Winnow.Web.Tests.Stories;

/// <summary>
/// User story 1: paste a link, get the gist (spec US1 scenarios S1–S6), through the real web app with fakes behind it.
/// How a page shows it is tested in a browser (Winnow.E2E.Tests/Interface/US1_*).
/// </summary>
public sealed class US1_GetGistTests : IDisposable
{
    private const string TalkVideo = "Jcl3--cbULk"; // human English captions, 1539 s
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public US1_GetGistTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    /// <summary>Four key points on caption starts spread through the transcript; the second carries a verbatim quote.</summary>
    private static GistOutput GistAt(CaptionContent content, string tldr = "Schools should nurture creativity as much as literacy.")
    {
        var n = content.Segments.Count;
        var picks = new[] { 0, n / 4, n / 2, 3 * n / 4 };
        return new GistOutput(
            tldr,
            [.. picks.Select((p, i) => new KeyPointOutput($"Key point number {i + 1}", (int)Math.Floor(content.Segments[p].StartSeconds), i == 1 ? content.Segments[p].Text : null))],
            "Teachers and parents.",
            []);
    }

    private (CaptionContent Content, ManualResetEventSlim Gate) Prepare(string video = TalkVideo, string track = "en", TranscriptKind kind = TranscriptKind.Human, string language = "en", string verdict = "skim") =>
        Prepare(video, FixtureCaptions.Load(video, track, kind, language), verdict);

    private (CaptionContent Content, ManualResetEventSlim Gate) Prepare(string video, CaptionContent content, string verdict = "skim")
    {
        var gate = new ManualResetEventSlim(false);
        _app.Captions.For(video, () =>
        {
            gate.Wait(Wait);
            return CaptionResult.Success(content);
        });
        _app.Llm.Returns(GistAt(content)).ReturnsVerdict(verdict, "It is funny and thoughtful.", jumpTo: verdict == "skim" ? ["K3"] : []);
        return (content, gate);
    }

    private Task<string> SubmitAndGetIdAsync(string link) => _browser.SubmitLinkAsync(link, Ct).ItemIdAsync();

    private Task<ItemDetail> WaitForDoneAsync(string id) => WaitForStatusAsync(id, ItemStatus.Done);

    private async Task<ItemDetail> WaitForStatusAsync(string id, ItemStatus status)
    {
        await _app.WaitForItemAsync(id, i => i.Status == status, Ct);
        return await _browser.GetItemAsync(id, Ct);
    }

    [Fact]
    public async Task US1_S1_Submitting_a_link_shows_a_status_and_the_gist_arrives_on_the_event_stream()
    {
        var (_, gate) = Prepare();
        using var events = await SseReader.ConnectAsync(_browser, "/api/v1/events", Ct);
        Assert.Equal("ready", (await events.ReadAsync(Wait, Ct)).Name);

        var submitted = await _browser.SubmitLinkAsync($"https://www.youtube.com/watch?v={TalkVideo}", Ct);
        Assert.Equal(HttpStatusCode.Accepted, submitted.StatusCode);
        var id = await Task.FromResult(submitted).ItemIdAsync();
        Task<SseMessage> Status(string status) => events.ReadUntilAsync(
            m => m.Name == "item" && JsonDocument.Parse(m.Data).RootElement is var item && item.GetProperty("id").GetString() == id && item.GetProperty("status").GetString() == status, Wait, Ct);
        await Status("fetching_captions"); // a worker takes it a moment after the submit
        Assert.Null((await _browser.GetItemAsync(id, Ct)).Gist);

        gate.Set();
        await Status("done");

        var gist = (await _browser.GetItemAsync(id, Ct)).Gist!;
        Assert.Equal("Schools should nurture creativity as much as literacy.", gist.Tldr);
        Assert.Equal("Key point number 1", gist.KeyPoints[0].Text);
    }

    [Fact]
    public async Task US1_S2_Each_key_point_links_to_the_video_at_its_timestamp()
    {
        var (content, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var item = await WaitForDoneAsync(id);

        var n = content.Segments.Count;
        var seconds = new[] { 0, n / 4, n / 2, 3 * n / 4 }.Select(i => (int)Math.Floor(content.Segments[i].StartSeconds));
        Assert.Equal(seconds.Select(s => $"https://www.youtube.com/watch?v={TalkVideo}&t={s}s"), item.Gist!.KeyPoints.Select(k => k.VideoUrl));
    }

    [Fact]
    public async Task US1_S3_The_gist_shows_title_channel_duration_and_a_link_to_the_original()
    {
        var (_, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var item = await WaitForDoneAsync(id);

        Assert.Equal(
            ("Blender Conference 2019 Keynote - Ton Roosendaal", "Blender", 1539, $"https://www.youtube.com/watch?v={TalkVideo}"),
            (item.Video.Title, item.Video.ChannelName, item.Video.DurationSeconds!.Value, item.Video.Url));
        Assert.Equal(("Schools should nurture creativity as much as literacy.", "Teachers and parents."), (item.Gist!.Tldr, item.Gist.Audience));
    }

    [Fact]
    public async Task US1_S3_The_verdict_comes_apart_from_the_gist_as_a_suggestion_and_marks_what_is_worth_jumping_to()
    {
        var (_, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var item = await WaitForDoneAsync(id);

        Assert.Equal("skim", item.Verdict);
        Assert.Equal(("skim", "It is funny and thoughtful."), (item.Gist!.Suggestion!.Verdict, item.Gist.Suggestion.Reason));
        Assert.Equal([false, false, true, false], item.Gist.KeyPoints.Select(k => k.WorthJumpingTo));
    }

    [Fact]
    public async Task US1_S4_The_transcript_has_timestamped_links_and_key_points_link_to_matching_anchors()
    {
        var (content, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var item = await WaitForDoneAsync(id);

        // The page makes its links and anchors from the whole seconds of these.
        var transcript = (await _browser.GetFromJsonAsync<Winnow.Web.Api.Contracts.Transcript>($"/api/v1/items/{id}/transcript", Ct))!;
        Assert.Equal(content.Segments.Select(s => (s.StartSeconds, s.Text)), transcript.Segments.Select(s => (s.StartSeconds, s.Text)));
        var lines = transcript.Segments.Select(s => (int)Math.Floor(s.StartSeconds)).ToHashSet();
        Assert.Equal(4, item.Gist!.KeyPoints.Count);
        Assert.All(item.Gist.KeyPoints, k => Assert.Contains(k.StartSeconds, lines));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=Jcl3--cbULk")]
    [InlineData("https://youtu.be/Jcl3--cbULk?si=tracking")]
    [InlineData("https://m.youtube.com/watch?v=Jcl3--cbULk")]
    [InlineData("https://www.youtube.com/shorts/Jcl3--cbULk")]
    [InlineData("https://www.youtube.com/watch?v=Jcl3--cbULk&t=90s")]
    [InlineData("https://www.youtube.com/watch?v=Jcl3--cbULk&list=PLabc&index=2")]
    [InlineData("https://www.youtube.com/embed/Jcl3--cbULk")]
    public async Task US1_S5_Every_common_url_form_is_recognised_as_the_same_video(string link)
    {
        var (_, gate) = Prepare();
        var first = await SubmitAndGetIdAsync("https://www.youtube.com/watch?v=" + TalkVideo);

        var again = await SubmitAndGetIdAsync(link);

        Assert.Equal(first, again);
        gate.Set();
        await WaitForDoneAsync(first);
        Assert.Equal([TalkVideo], _app.Captions.Fetched);
    }

    [Fact]
    public async Task US1_S5_Resubmitting_a_video_returns_the_existing_item_instead_of_an_error()
    {
        var (_, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://youtu.be/{TalkVideo}");
        await WaitForDoneAsync(id);

        var response = await _browser.SubmitLinkAsync($"https://www.youtube.com/watch?v={TalkVideo}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(id, await Task.FromResult(response).ItemIdAsync());
        Assert.Single(_app.Llm.Requests, r => r.Task == "gist");
    }

    [Theory]
    [InlineData("", "invalid_request", "field is required")]
    [InlineData("not a link", "invalid_url", "doesn't look like a YouTube video link")]
    [InlineData("https://example.com/watch?v=Jcl3--cbULk", "invalid_url", "doesn't look like a YouTube video link")]
    [InlineData("https://www.youtube.com/playlist?list=PL123", "invalid_url", "doesn't look like a YouTube video link")]
    public async Task US1_S5_An_invalid_link_is_refused_with_a_reason_and_queues_nothing(string link, string code, string reason)
    {
        var response = await _browser.SubmitLinkAsync(link, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Contains(reason, problem.GetProperty("detail").GetString());
        var items = _app.Services.GetRequiredService<IItemRepository>();
        Assert.Empty(await items.ListNewestFirstAsync(null, 10, Ct));
        Assert.Empty(_app.Captions.Fetched);
    }

    [Fact]
    public async Task US1_S6_Auto_generated_captions_are_called_out()
    {
        var (_, gate) = Prepare("aqz-KE-bpKQ", AutoCaptionsWithSpeech());
        gate.Set();
        var id = await SubmitAndGetIdAsync("https://www.youtube.com/watch?v=aqz-KE-bpKQ");

        var item = await WaitForDoneAsync(id);

        Assert.Equal("auto_generated", item.Gist!.Captions.Kind);
    }

    [Fact]
    public async Task US1_S6_Captions_in_another_language_than_the_gist_are_called_out()
    {
        var (content, gate) = Prepare("z04waXBXrAM", "de", TranscriptKind.Human, "de");
        Assert.NotEmpty(content.Segments);
        gate.Set();
        var id = await SubmitAndGetIdAsync("https://www.youtube.com/watch?v=z04waXBXrAM");

        var item = await WaitForDoneAsync(id);

        Assert.Equal(("de", "en"), (item.Gist!.Captions.Language, item.Gist.Language));
    }

    [Fact]
    public async Task US1_S6_A_partial_gist_lists_the_parts_it_does_not_cover()
    {
        var items = _app.Services.GetRequiredService<IItemRepository>();
        var item = Item.Create("01PARTIAL0000000000000000AA", YouTubeVideoId.FromValue(TalkVideo), "https://youtu.be/" + TalkVideo, _app.Time.GetUtcNow());
        item.Claim("w", _app.Time.GetUtcNow().AddMinutes(5), _app.Time.GetUtcNow());
        item.BeginSummarising(_app.Time.GetUtcNow());
        await items.AddAsync(item, Ct);
        var content = FixtureCaptions.Load(TalkVideo, "en", TranscriptKind.Human, "en");
        await items.SaveTranscriptAsync(Transcript.Create(item.Id, "en", TranscriptKind.Human, content.Segments), Ct);
        var points = new[] { 0, 10, 20 }.Select(i => new KeyPointDraft("A point", (int)content.Segments[i].StartSeconds, null)).ToList();
        await items.SaveGistAsync(Gist.Create(item.Id, "en", "Tldr", "who", points, [new TimeRange(300, 900)], [], "p", "m", _app.Time.GetUtcNow(), 1203), Ct);
        item.Complete(_app.Time.GetUtcNow());
        await items.UpdateAsync(item, Ct);

        var gist = (await _browser.GetItemAsync(item.Id, Ct)).Gist!;

        Assert.Equal("partial", gist.Completeness);
        Assert.Equal([new UncoveredRange(300, 900)], gist.UncoveredRanges);
    }

    [Fact]
    public async Task US1_A_failed_video_shows_the_reason_in_plain_language()
    {
        _app.Captions.For(TalkVideo, CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var item = await WaitForStatusAsync(id, ItemStatus.Failed);

        Assert.Equal(("failed", "This video has no captions in its own language."), (item.Status, item.Failure!.Message));
        Assert.Empty(_app.Llm.Requests);
    }

    [Fact]
    public async Task US1_An_unknown_item_is_a_404()
    {
        var item = await _browser.GetAsync("/api/v1/items/NOSUCHITEM", Ct);
        var transcript = await _browser.GetAsync("/api/v1/items/NOSUCHITEM/transcript", Ct);

        Assert.Equal(HttpStatusCode.NotFound, item.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, transcript.StatusCode);
    }

    private static CaptionContent AutoCaptionsWithSpeech()
    {
        var segments = Enumerable.Range(0, 40).Select(i => new TranscriptSegment(i * 3, 3, $"this is spoken sentence number {i} about nothing")).ToList();
        var details = new VideoDetails("Short clip", "Someone", null, 120, null, null);
        return new CaptionContent(details, "en", TranscriptKind.AutoGenerated, segments);
    }
}
