using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.Processing;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>Spec 003 US5: see whether it helps.</summary>
public sealed class US5_CheckTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;
    private readonly ManualResetEventSlim _gate = new(false);

    public US5_CheckTests()
    {
        _browser = _app.CreateBrowser();
        _app.Llm.Recorder = _app.Services.GetRequiredService<ILlmCallRecorder>();
    }

    public void Dispose()
    {
        _gate.Set();
        _browser.Dispose();
        _app.Dispose();
        _gate.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<string> RatedAsync(int number, string verdict = "Skip", bool watched = false, bool additions = true)
    {
        var id = await _app.SeedGistAsync($"video{number:000000}", $"Number {number:00}.", additions: additions ? [] : null, cancellationToken: Ct);
        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", verdict));
        if (watched)
        {
            await _browser.TapAsync($"/items/{id}/watched", Ct, ("watched", "true"));
        }

        _app.Time.Advance(TimeSpan.FromSeconds(1));
        return id;
    }

    private Task<HttpResponseMessage> StartAsync() => _browser.PostFormAsync("/taste/check", [], cancellationToken: Ct);

    private Task<string> CheckPageAsync() => _browser.PageAsync("/taste/check", Ct);

    private async Task<string> FinishedPageAsync()
    {
        await StartAsync();
        await EndedAsync();
        return await CheckPageAsync();
    }

    private async Task EndedAsync()
    {
        var runner = _app.Services.GetRequiredService<TasteCheckRunner>();
        var deadline = DateTime.UtcNow + Wait;
        while (runner.RunningId is not null)
        {
            Assert.True(DateTime.UtcNow < deadline, "The check did not end.");
            await Task.Delay(10, Ct);
        }
    }

    /// <summary>With the owner's part (the ratings or their description) it says "skip", without it "watch".</summary>
    private void OwnersTasteSaysSkip(params string[] exceptTitles) => _app.Llm.JudgesBy = r =>
        new VerdictOutput("Because.", r.UserContent.StartsWith("Ratings:", StringComparison.Ordinal) && !exceptTitles.Any(t => r.UserContent[r.UserContent.IndexOf("The gist to judge:", StringComparison.Ordinal)..].Contains(t, StringComparison.Ordinal)) ? "skip" : "watch", [], false);

    [Fact]
    public async Task US5_S1_Before_it_starts_I_am_told_how_many_gists_lists_and_calls_it_takes()
    {
        await RatedAsync(1);
        await RatedAsync(2, additions: false);
        await RatedAsync(3, additions: false);

        var page = await CheckPageAsync();

        Assert.Contains("It will judge 3 gists twice, with 8 model calls in all.", page);
        Assert.Contains("2 gists have no list of what watching adds yet.", page);
        Assert.Empty(_app.Llm.Requests);
        Assert.Contains("href=\"/taste/check\"", await _browser.PageAsync("/taste", Ct));
        Assert.DoesNotContain("$", page.Split("<main", 2)[1].Split("<script", 2)[0]);
    }

    [Fact]
    public async Task Without_ratings_it_cannot_be_started()
    {
        var page = await CheckPageAsync();
        Assert.Contains("You have not rated anything yet", page);
        Assert.DoesNotContain(">Start<", page);

        await StartAsync();

        Assert.Contains("You have not rated anything yet", await CheckPageAsync());
    }

    [Fact]
    public async Task US5_S2_It_goes_on_while_a_new_video_is_processed_as_usual()
    {
        await RatedAsync(1);
        await RatedAsync(2);
        _app.Llm.ReturnsVerdictAfter(_gate, "skip", "Slow.");
        Assert.Equal("/taste/check", (await StartAsync()).Headers.Location!.OriginalString);
        Assert.Contains("Checking… 0 of 2", await CheckPageAsync());
        while (_app.Llm.Requests.Count == 0)
        {
            await Task.Delay(10, Ct);
        }

        _app.Captions.For("newnewnew01", CaptionResult.Success(new CaptionContent(
            new VideoDetails("The new one", "A channel", null, 600, null, null), "en", TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i}"))])));
        _app.Llm.Returns(new GistOutput("A gist.", [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "Anyone.", []));
        var id = (await _browser.SubmitLinkAsync("https://youtu.be/newnewnew01", Ct)).ItemIdFromRedirect();
        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.Done, Ct);
        Assert.Contains("Checking…", await CheckPageAsync());

        _gate.Set();
        await EndedAsync();

        Assert.Contains("Result", await CheckPageAsync());
    }

    [Fact]
    public async Task US5_S3_The_result_shows_how_often_each_agrees_and_where_mine_still_differs()
    {
        for (var i = 1; i <= 9; i++)
        {
            await RatedAsync(i, watched: i <= 2);
        }

        var right = await RatedAsync(10, "Watch", watched: true);
        var wrong = await RatedAsync(11, "Watch");
        var deleted = await RatedAsync(12, "Skim");
        await _browser.PostFormAsync($"/items/{deleted}/delete", [], cancellationToken: Ct);
        OwnersTasteSaysSkip("Number 10.");

        var page = await FinishedPageAsync();

        // Row by row: all, watch, skim, skip, watched. First the default taste, then mine.
        var cells = System.Text.RegularExpressions.Regex.Matches(page, "<td>([^<]+)</td>").Select(m => m.Groups[1].Value);
        Assert.Equal(["2 of 12", "10 of 12", "2 of 2", "1 of 2", "0 of 1", "0 of 1", "0 of 9", "9 of 9", "1 of 3", "3 of 3"], cells);
        var differences = page.Split("id=\"differences\"")[1];
        Assert.Contains($"href=\"/items/{wrong}\">Number 11.</a>", differences);
        Assert.Contains("You: Worth watching", differences);
        Assert.Contains("Suggestion: Safe to skip", differences);
        Assert.Contains("gist deleted", differences);
        Assert.DoesNotContain(right, differences);
        Assert.Contains("2 gists would be a Skip against your word. 0 of them would have been marked as a close call.", page);
        Assert.DoesNotContain("Too few", page);
        Assert.DoesNotContain("changed since", page);

        await _browser.PostFormAsync("/taste/description", [new("text", "Mine.")], cancellationToken: Ct);
        Assert.Contains("Your description has changed since.", await CheckPageAsync());
    }

    [Fact]
    public async Task US5_S4_My_rating_of_an_item_is_not_among_what_the_model_is_given_for_it()
    {
        await RatedAsync(1, "Watch");
        await RatedAsync(2, "Skip");

        await FinishedPageAsync();

        var withRatings = _app.Llm.Requests.Where(r => r.UserContent.StartsWith("Ratings:", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, withRatings.Count);
        Assert.All(withRatings, r =>
        {
            var (ratings, gist) = (r.UserContent.Split("The gist to judge:")[0], r.UserContent.Split("The gist to judge:")[1]);
            var own = gist.Contains("Number 01.", StringComparison.Ordinal) ? "Number 01." : "Number 02.";
            Assert.DoesNotContain(own, ratings);
        });
    }

    [Fact]
    public async Task US5_S5_Under_ten_rated_gists_it_says_that_this_is_too_few()
    {
        for (var i = 1; i <= 9; i++)
        {
            await RatedAsync(i);
        }

        Assert.Contains("Too few ratings to conclude anything.", await FinishedPageAsync());
    }

    [Fact]
    public async Task US5_S6_Its_details_say_which_model_and_how_many_tokens()
    {
        await RatedAsync(1, additions: false);
        _app.Llm.Returns(new AdditionsOutput([]), inputTokens: 5000, outputTokens: 400);

        var page = await FinishedPageAsync();

        var details = page.Split("<details>")[1];
        Assert.Contains("with 5,200 tokens read and 500 written", details); // the list, and two verdicts of 100 and 50
        Assert.DoesNotContain("tokens", page.Split("<main", 2)[1].Split("<details>")[0]);
    }

    [Fact]
    public async Task US5_S7_Lists_that_one_check_wrote_the_next_one_has_not_to_write()
    {
        var older = await RatedAsync(1, additions: false);
        _app.Llm.Returns(new AdditionsOutput([new(300, "a proof", "substance")]));
        var suggestion = (await _app.Services.GetRequiredService<ITasteRepository>().GetSuggestionAsync(older, Ct))!.Id;

        var page = await FinishedPageAsync();

        Assert.Contains("It will judge 1 gist twice, with 2 model calls in all.", page);
        Assert.DoesNotContain("no list of what watching adds", page);
        var gist = await _browser.PageAsync($"/items/{older}", Ct);
        Assert.Contains("a proof", gist);
        Assert.Equal(suggestion, (await _app.Services.GetRequiredService<ITasteRepository>().GetSuggestionAsync(older, Ct))!.Id);
    }

    [Fact]
    public async Task Gists_that_could_not_be_judged_are_reported_and_a_wrong_skip_can_be_a_close_call()
    {
        await RatedAsync(1, "Watch");
        await RatedAsync(2, "Watch");
        _app.Llm.FailsVerdict(LlmErrorKind.InvalidOutput).ReturnsVerdict("watch").ReturnsVerdict("skip", closeCall: true);

        var page = await FinishedPageAsync();

        Assert.Contains("1 gist could not be judged and is not counted.", page);
        Assert.Contains("1 gist would be a Skip against your word. 1 of them would have been marked as a close call.", page);
        Assert.Contains("Close call", page.Split("id=\"differences\"")[1]);
    }

    [Fact]
    public async Task It_can_be_stopped_and_the_last_result_stays()
    {
        await RatedAsync(1);
        await FinishedPageAsync();
        _app.Llm.ReturnsVerdictAfter(_gate, "skip", "Slow.");
        await StartAsync();
        Assert.Contains("Last result", await CheckPageAsync());

        var response = await _browser.TapAsync("/taste/check/stop", Ct);

        Assert.Equal((HttpStatusCode.NoContent, "/taste/check"), (response.StatusCode, response.Headers.GetValues("HX-Redirect").Single()));
        var page = await CheckPageAsync();
        Assert.Contains("The last check was stopped after 0 of 1.", page);
        Assert.Contains("<table class=\"counts\">", page);
        Assert.Contains(">Start<", page);
        Assert.Equal("/taste/check", (await _browser.GetAsync("/taste/check/stop", Ct)).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task When_all_judged_ratings_are_removed_one_by_one_there_is_no_result_left_to_show()
    {
        var id = await RatedAsync(1);
        await FinishedPageAsync();

        await _browser.TapAsync($"/items/{id}/rating/remove", Ct);

        Assert.DoesNotContain("Result", await CheckPageAsync());
    }

    [Fact]
    public async Task Its_progress_comes_over_the_live_stream_which_closes_at_the_end()
    {
        await RatedAsync(1);
        await RatedAsync(2);
        _app.Llm.ReturnsVerdictAfter(_gate, "skip", "Slow.");
        await StartAsync();
        Assert.Contains("sse-connect=\"/events?view=check\"", await CheckPageAsync());
        using var events = await SseReader.ConnectAsync(_browser, "/events?view=check", Ct);
        var first = await events.ReadUntilAsync(m => m.Name is not null, Wait, Ct);
        Assert.Equal("check", first.Name);
        Assert.Contains("0 of 2", first.Data);

        await _browser.TapAsync($"/items/{await RatedAsync(3)}/watched", Ct, ("watched", "true")); // changes of items are not for this page
        _gate.Set();

        var seen = new List<SseMessage>();
        do
        {
            seen.Add(await events.ReadUntilAsync(m => m.Name is not null, Wait, Ct));
        }
        while (seen[^1].Name != "finished");
        Assert.All(seen.SkipLast(1), m => Assert.Equal("check", m.Name));
        Assert.Contains("Result", seen[^2].Data);
        await Assert.ThrowsAsync<EndOfStreamException>(() => events.ReadAsync(Wait, Ct));
    }

    [Fact]
    public async Task A_page_that_connects_after_the_end_gets_the_result_at_once()
    {
        await RatedAsync(1);
        await FinishedPageAsync();

        using var events = await SseReader.ConnectAsync(_browser, "/events?view=check", Ct);

        Assert.Contains("Result", (await events.ReadUntilAsync(m => m.Name == "check", Wait, Ct)).Data);
        Assert.Equal("finished", (await events.ReadUntilAsync(m => m.Name is not null, Wait, Ct)).Name);
    }
}
