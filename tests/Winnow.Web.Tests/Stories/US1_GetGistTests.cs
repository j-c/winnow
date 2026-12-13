using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories;

/// <summary>User story 1: paste a link, get the gist (spec US1 scenarios S1–S6), through the real web app with fakes behind it.</summary>
public sealed partial class US1_GetGistTests : IDisposable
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
    private static GistOutput GistAt(CaptionContent content, string verdict = "skim", string tldr = "Schools should nurture creativity as much as literacy.")
    {
        var n = content.Segments.Count;
        var picks = new[] { 0, n / 4, n / 2, 3 * n / 4 };
        return new GistOutput(
            tldr,
            [.. picks.Select((p, i) => new KeyPointOutput($"Key point number {i + 1}", (int)Math.Floor(content.Segments[p].StartSeconds), i == 1 ? content.Segments[p].Text : null, verdict == "skim" && i == 2))],
            verdict,
            "It is funny and thoughtful.",
            "Teachers and parents.");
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
        _app.Llm.Returns(GistAt(content, verdict));
        return (content, gate);
    }

    private async Task<string> SubmitAndGetIdAsync(string link)
    {
        var response = await _browser.SubmitLinkAsync(link, Ct);
        return response.ItemIdFromRedirect();
    }

    private Task<string> WaitForDoneAsync(string id) => WaitForPageAsync(id, "done");

    private async Task<string> WaitForPageAsync(string id, string status)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (DateTime.UtcNow < deadline)
        {
            var html = await _browser.GetStringAsync($"/items/{id}", Ct);
            if (html.Contains($"data-status=\"{status}\"", StringComparison.Ordinal))
            {
                return html;
            }

            await Task.Delay(50, Ct);
        }

        throw new TimeoutException($"The item never became {status}.");
    }

    [Fact]
    public async Task US1_S1_Submitting_a_link_shows_a_status_and_the_gist_arrives_on_the_event_stream()
    {
        var (_, gate) = Prepare();

        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");
        var page = await WaitForPageAsync(id, "fetchingcaptions"); // a worker takes it a moment after the submit
        Assert.Contains("Reading the captions", page);
        Assert.Contains($"sse-connect=\"/events?item={id}\"", page);
        Assert.Contains($"sse-swap=\"item-{id}\"", page);

        using var events = await SseReader.ConnectAsync(_browser, "/events", Ct);
        Assert.Equal("text/event-stream", events.Response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-cache", events.Response.Headers.CacheControl?.ToString());
        Assert.Equal("no", events.Response.Headers.GetValues("X-Accel-Buffering").Single());
        var snapshot = await events.ReadUntilAsync(m => m.Name == $"item-{id}", Wait, Ct);
        Assert.Contains("Reading the captions", snapshot.Data);

        gate.Set();
        var done = await events.ReadUntilAsync(m => m.Name == $"item-{id}" && m.Data.Contains("data-status=\"done\""), Wait, Ct);
        Assert.Contains("Schools should nurture creativity", done.Data);
        Assert.Contains("Key point number 1", done.Data);
    }

    [Fact]
    public async Task US1_S2_Each_key_point_links_to_the_video_at_its_timestamp()
    {
        var (content, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var html = await WaitForDoneAsync(id);

        var n = content.Segments.Count;
        foreach (var i in new[] { 0, n / 4, n / 2, 3 * n / 4 })
        {
            var seconds = (int)Math.Floor(content.Segments[i].StartSeconds);
            Assert.Contains($"href=\"https://www.youtube.com/watch?v={TalkVideo}&amp;t={seconds}s\"", html);
        }
    }

    [Fact]
    public async Task US1_S3_The_gist_shows_title_channel_duration_and_a_link_to_the_original()
    {
        var (_, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var html = await WaitForDoneAsync(id);

        Assert.Contains("Blender Conference 2019 Keynote", html);
        Assert.Contains(">Blender<", html);
        Assert.Contains("25:39", html);
        Assert.Contains($"href=\"https://www.youtube.com/watch?v={TalkVideo}\"", html);
        Assert.Contains("Schools should nurture creativity as much as literacy.", html);
        Assert.Contains("Teachers and parents.", html);
    }

    [Fact]
    public async Task US1_S3_The_verdict_comes_between_the_tldr_and_the_key_points_and_is_worded_as_a_suggestion()
    {
        var (_, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var html = await WaitForDoneAsync(id);

        var tldr = html.IndexOf("Schools should nurture", StringComparison.Ordinal);
        var points = html.IndexOf("Key point number 4", StringComparison.Ordinal);
        var verdict = html.IndexOf("Suggestion:", StringComparison.Ordinal);
        Assert.True(tldr >= 0 && tldr < verdict && verdict < points, "the TL;DR, then the verdict, then key points");
        Assert.Contains("Worth skimming", html);
        Assert.Contains("worth jumping to", html);
    }

    [Fact]
    public async Task US1_S4_The_transcript_has_timestamped_links_and_key_points_link_to_matching_anchors()
    {
        var (content, gate) = Prepare();
        gate.Set();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var html = await WaitForDoneAsync(id);

        Assert.Contains("<details class=\"transcript\">", html);
        var first = content.Segments[0];
        Assert.Contains($"id=\"t{(int)Math.Floor(first.StartSeconds)}\"", html);
        Assert.Contains(first.Text.Replace("'", "&#x27;"), html);
        foreach (var segment in content.Segments)
        {
            Assert.Contains($"watch?v={TalkVideo}&amp;t={(int)Math.Floor(segment.StartSeconds)}s", html);
        }

        var anchors = KeyPointAnchor().Matches(html).Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(4, anchors.Count);
        Assert.All(anchors, a => Assert.Contains($"id=\"{a}\"", html));
    }

    [Fact]
    public async Task US1_S4_The_transcript_endpoint_serves_it_once_the_item_is_done()
    {
        var (_, gate) = Prepare();
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var before = await _browser.GetStringAsync($"/items/{id}/transcript", Ct);
        Assert.DoesNotContain("<details", before);
        gate.Set();
        await WaitForDoneAsync(id);
        var after = await _browser.GetStringAsync($"/items/{id}/transcript", Ct);

        Assert.Contains("<details class=\"transcript\">", after);
        Assert.Contains($"hx-get=\"/items/{id}/transcript\"", after);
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

        Assert.Equal(id, response.ItemIdFromRedirect());
        Assert.Single(_app.Llm.Requests, r => r.Task == "gist");
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a link")]
    [InlineData("https://example.com/watch?v=Jcl3--cbULk")]
    [InlineData("https://www.youtube.com/playlist?list=PL123")]
    public async Task US1_S5_An_invalid_link_shows_an_inline_error_and_queues_nothing(string link)
    {
        var response = await _browser.SubmitLinkAsync(link, Ct);
        var html = await response.Content.ReadAsStringAsync(Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("doesn&#x27;t look like a YouTube video link", html);
        Assert.Contains("role=\"alert\"", html);
        var items = _app.Services.GetRequiredService<IItemRepository>();
        Assert.Empty(await items.ListUnfinishedAsync(Ct));
        Assert.Empty(_app.Captions.Fetched);
    }

    [Fact]
    public async Task US1_S5_A_post_without_the_antiforgery_token_is_refused()
    {
        var response = await _browser.PostAsync("/items", new FormUrlEncodedContent([new("Link", $"https://youtu.be/{TalkVideo}")]), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_app.Captions.Fetched);
    }

    [Fact]
    public async Task US1_S6_Auto_generated_captions_are_called_out()
    {
        var (_, gate) = Prepare("aqz-KE-bpKQ", AutoCaptionsWithSpeech());
        gate.Set();
        var id = await SubmitAndGetIdAsync("https://www.youtube.com/watch?v=aqz-KE-bpKQ");

        var html = await WaitForDoneAsync(id);

        Assert.Contains("generated automatically by YouTube", html);
        Assert.Contains("generated automatically", html);
    }

    [Fact]
    public async Task US1_S6_Captions_in_another_language_than_the_gist_are_called_out()
    {
        var (content, gate) = Prepare("z04waXBXrAM", "de", TranscriptKind.Human, "de");
        Assert.NotEmpty(content.Segments);
        gate.Set();
        var id = await SubmitAndGetIdAsync("https://www.youtube.com/watch?v=z04waXBXrAM");

        var html = await WaitForDoneAsync(id);

        Assert.Contains("captions are in German", html);
        Assert.Contains("this gist is written in English", html);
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
        var points = new[] { 0, 10, 20 }.Select(i => new KeyPointDraft("A point", (int)content.Segments[i].StartSeconds, null, false)).ToList();
        await items.SaveGistAsync(Gist.Create(item.Id, "en", "Tldr", Verdict.Watch, "why", "who", points, [new TimeRange(300, 900)], "p", "m", _app.Time.GetUtcNow(), 1203), Ct);
        item.Complete(_app.Time.GetUtcNow());
        await items.UpdateAsync(item, Ct);

        var html = await _browser.GetStringAsync($"/items/{item.Id}", Ct);

        Assert.Contains("does not cover the whole video", html);
        Assert.Contains("5:00&#x2013;15:00", html);
    }

    [Fact]
    public async Task US1_A_failed_video_shows_the_reason_in_plain_language()
    {
        _app.Captions.For(TalkVideo, CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");

        var deadline = DateTime.UtcNow + Wait;
        string html;
        do
        {
            html = await _browser.GetStringAsync($"/items/{id}", Ct);
            await Task.Delay(50, Ct);
        }
        while (!html.Contains("data-status=\"failed\"", StringComparison.Ordinal) && DateTime.UtcNow < deadline);

        Assert.Contains("Couldn&#x27;t make a gist", html);
        Assert.Contains("This video has no captions in its own language.", html);
        Assert.Empty(_app.Llm.Requests);
    }

    [Fact]
    public async Task US1_An_unknown_item_is_a_404()
    {
        var page = await _browser.GetAsync("/items/NOSUCHITEM", Ct);
        var status = await _browser.GetAsync("/items/NOSUCHITEM/status", Ct);

        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, status.StatusCode);
    }

    [Fact]
    public async Task US1_The_home_page_has_the_submit_box_and_the_status_fragment_resyncs()
    {
        var (_, gate) = Prepare();
        gate.Set();
        var home = await _browser.GetStringAsync("/", Ct);
        var id = await SubmitAndGetIdAsync($"https://www.youtube.com/watch?v={TalkVideo}");
        await WaitForDoneAsync(id);

        var fragment = await _browser.GetStringAsync($"/items/{id}/status", Ct);

        Assert.Contains("name=\"Link\"", home);
        Assert.Contains("__RequestVerificationToken", home);
        Assert.StartsWith("<article", fragment);
        Assert.Contains("data-status=\"done\"", fragment);
    }

    private static CaptionContent AutoCaptionsWithSpeech()
    {
        var segments = Enumerable.Range(0, 40).Select(i => new TranscriptSegment(i * 3, 3, $"this is spoken sentence number {i} about nothing")).ToList();
        var details = new VideoDetails("Short clip", "Someone", null, 120, null, null);
        return new CaptionContent(details, "en", TranscriptKind.AutoGenerated, segments);
    }

    [GeneratedRegex("class=\"in-transcript\" href=\"#(t\\d+)\"")]
    private static partial Regex KeyPointAnchor();
}
