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

/// <summary>Spec 003 US5: see whether it helps. How the page shows it is tested in Winnow.E2E.Tests/Interface/US5_CheckTests.cs.</summary>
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

    private async Task<string> RatedAsync(int number, string verdict = "skip", bool watched = false, bool additions = true)
    {
        var id = await _app.SeedGistAsync($"video{number:000000}", $"Number {number:00}.", additions: additions ? [] : null, cancellationToken: Ct);
        await _browser.RateAsync(id, verdict, Ct);
        if (watched)
        {
            await _browser.SetWatchedAsync(id, true, Ct);
        }

        _app.Time.Advance(TimeSpan.FromSeconds(1));
        return id;
    }

    private Task<HttpResponseMessage> StartAsync() => _browser.CallAsync(HttpMethod.Post, "/taste/check", cancellationToken: Ct);

    private Task<Winnow.Web.Api.Contracts.TasteCheckStatus> CheckAsync() => _browser.GetCheckAsync(Ct);

    private async Task<Winnow.Web.Api.Contracts.CheckOutcome> OutcomeAsync()
    {
        Assert.Equal(HttpStatusCode.Accepted, (await StartAsync()).StatusCode);
        await EndedAsync();
        return (await CheckAsync()).Latest!;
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

        var check = await CheckAsync();

        Assert.Equal(new Winnow.Web.Api.Contracts.CheckPlan(Gists: 3, MissingAdditions: 2, ModelCalls: 8), check.Plan);
        Assert.Equal((null, null, null), (check.Running, check.Unfinished, check.Latest));
        Assert.Empty(_app.Llm.Requests);
    }

    [Fact]
    public async Task Without_ratings_it_cannot_be_started()
    {
        Assert.Equal(0, (await CheckAsync()).Plan.Gists);

        var response = await StartAsync();

        Assert.Equal((HttpStatusCode.Conflict, "nothing_rated"), (response.StatusCode, await response.ProblemCodeAsync(Ct)));
        Assert.Null((await CheckAsync()).Running);
    }

    [Fact]
    public async Task US5_S2_It_goes_on_while_a_new_video_is_processed_as_usual()
    {
        await RatedAsync(1);
        await RatedAsync(2);
        _app.Llm.ReturnsVerdictAfter(_gate, "skip", "Slow.");
        Assert.Equal(HttpStatusCode.Accepted, (await StartAsync()).StatusCode);
        var running = (await CheckAsync()).Running!;
        Assert.Equal((0, 2), (running.Done, running.Total));
        while (_app.Llm.Requests.Count == 0)
        {
            await Task.Delay(10, Ct);
        }

        _app.Captions.For("newnewnew01", CaptionResult.Success(new CaptionContent(
            new VideoDetails("The new one", "A channel", null, 600, null, null), "en", TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i}"))])));
        _app.Llm.Returns(new GistOutput("A gist.", [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "Anyone.", []));
        var id = await _browser.SubmitLinkAsync("https://youtu.be/newnewnew01", Ct).ItemIdAsync();
        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.Done, Ct);
        Assert.NotNull((await CheckAsync()).Running);

        _gate.Set();
        await EndedAsync();

        var ended = await CheckAsync();
        Assert.Null(ended.Running);
        Assert.NotNull(ended.Latest);
    }

    [Fact]
    public async Task US5_S3_The_result_shows_how_often_each_agrees_and_where_mine_still_differs()
    {
        for (var i = 1; i <= 9; i++)
        {
            await RatedAsync(i, watched: i <= 2);
        }

        await RatedAsync(10, "watch", watched: true);
        var wrong = await RatedAsync(11, "watch");
        var deleted = await RatedAsync(12, "skim");
        await _browser.DeleteGistAsync(deleted, Ct);
        OwnersTasteSaysSkip("Number 10.");

        var outcome = await OutcomeAsync();

        static (int, int)[] Counts(Winnow.Web.Api.Contracts.CheckCounts c) =>
            [(c.Agreed, c.Of), .. new[] { c.ByVerdict.Watch, c.ByVerdict.Skim, c.ByVerdict.Skip }.Select(v => (v.Agreed, v.Of)), (c.WatchedAgreed, c.WatchedOf)];
        Assert.Equal([(2, 12), (2, 2), (0, 1), (0, 9), (1, 3)], Counts(outcome.Default));
        Assert.Equal([(10, 12), (1, 2), (0, 1), (9, 9), (3, 3)], Counts(outcome.Current));
        Assert.Equal(
            [("Number 11.", wrong, "watch", "skip"), ("Number 12.", null, "skim", "skip")],
            outcome.Differences.OrderBy(d => d.Title, StringComparer.Ordinal).Select(d => (d.Title, d.ItemId, d.OwnersVerdict, d.Verdict)));
        Assert.Equal((2, 0, false, false), (outcome.WrongSkips, outcome.WrongSkipsMarkedClose, outcome.TooFew, outcome.TasteChangedSince));

        await _browser.DescribeAsync("Mine.", Ct);
        Assert.True((await CheckAsync()).Latest!.TasteChangedSince);
    }

    [Fact]
    public async Task US5_S4_My_rating_of_an_item_is_not_among_what_the_model_is_given_for_it()
    {
        await RatedAsync(1, "watch");
        await RatedAsync(2, "skip");

        await OutcomeAsync();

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

        Assert.True((await OutcomeAsync()).TooFew);
    }

    [Fact]
    public async Task US5_S6_Its_details_say_which_model_and_how_many_tokens()
    {
        await RatedAsync(1, additions: false);
        _app.Llm.Returns(new AdditionsOutput([]), inputTokens: 5000, outputTokens: 400);

        var outcome = await OutcomeAsync();

        Assert.Equal((5200, 500), (outcome.InputTokens, outcome.OutputTokens)); // the list, and two verdicts of 100 and 50
        Assert.Equal(("main", "test-model"), (outcome.Provider, outcome.Model));
    }

    [Fact]
    public async Task US5_S7_Lists_that_one_check_wrote_the_next_one_has_not_to_write()
    {
        var older = await RatedAsync(1, additions: false);
        _app.Llm.Returns(new AdditionsOutput([new(300, "a proof", "substance")]));
        var suggestion = (await _app.Services.GetRequiredService<ITasteRepository>().GetSuggestionAsync(older, Ct))!.Id;

        await OutcomeAsync();

        Assert.Equal(new Winnow.Web.Api.Contracts.CheckPlan(Gists: 1, MissingAdditions: 0, ModelCalls: 2), (await CheckAsync()).Plan);
        var gist = (await _browser.GetItemAsync(older, Ct)).Gist!;
        Assert.Equal(("a proof", suggestion), (Assert.Single(gist.Additions!).What, gist.Suggestion!.Id));
    }

    [Fact]
    public async Task Gists_that_could_not_be_judged_are_reported_and_a_wrong_skip_can_be_a_close_call()
    {
        await RatedAsync(1, "watch");
        await RatedAsync(2, "watch");
        _app.Llm.FailsVerdict(LlmErrorKind.InvalidOutput).ReturnsVerdict("watch").ReturnsVerdict("skip", closeCall: true);

        var outcome = await OutcomeAsync();

        Assert.Equal((1, 1, 1), (outcome.Failed, outcome.WrongSkips, outcome.WrongSkipsMarkedClose));
        Assert.True(Assert.Single(outcome.Differences).CloseCall);
    }

    [Fact]
    public async Task It_can_be_stopped_and_the_last_result_stays()
    {
        await RatedAsync(1);
        await OutcomeAsync();
        _app.Llm.ReturnsVerdictAfter(_gate, "skip", "Slow.");
        await StartAsync();
        Assert.NotNull((await CheckAsync()).Latest);

        var response = await _browser.CallAsync(HttpMethod.Delete, "/taste/check", cancellationToken: Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var check = await CheckAsync();
        Assert.Null(check.Running);
        Assert.Equal(("stopped", 0, 1), (check.Unfinished!.State, check.Unfinished.Done, check.Unfinished.Total));
        Assert.NotNull(check.Latest);
    }

    [Fact]
    public async Task When_all_judged_ratings_are_removed_one_by_one_there_is_no_result_left_to_show()
    {
        var id = await RatedAsync(1);
        await OutcomeAsync();

        await _browser.RemoveRatingAsync(id, Ct);

        Assert.Null((await CheckAsync()).Latest);
    }
}
