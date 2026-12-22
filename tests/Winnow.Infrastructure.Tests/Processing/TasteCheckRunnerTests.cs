using Microsoft.Extensions.Logging.Abstractions;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.Processing;
using Winnow.Infrastructure.Tests.Persistence;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Processing;

/// <summary>The check runs beside the workers (003 FR-030 to FR-033, research R11).</summary>
public sealed class TasteCheckRunnerTests : IAsyncLifetime
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    private PersistenceHarness _db = null!;
    private TasteCheckRunner _runner = null!;
    private readonly FakeLlmClient _llm = new();
    private readonly RecordingItemEvents _events = new();
    private readonly ManualResetEventSlim _gate = new(false);

    public async ValueTask InitializeAsync()
    {
        _db = await PersistenceHarness.CreateSqliteAsync("wal");
        _llm.Recorder = _db.Recorder;
        _runner = Runner();
        await _runner.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        _gate.Set();
        await _runner.StopAsync(default);
        _runner.Dispose();
        await _db.DisposeAsync();
        _gate.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Catalog : ILlmTaskCatalog
    {
        public LlmTaskInfo Get(string task) => new("main", "model-" + task, 100_000, 2_000);
    }

    private TasteCheckRunner Runner(ITasteCheckRepository? checks = null)
    {
        var description = new TasteDescriptionService(_db.Taste, _db.Clock);
        var writer = new AdditionsWriter(_llm, new Catalog(), new GistPipelineSettings("en", 15, 3.0), NullLogger<AdditionsWriter>.Instance);
        // One further try without a wait: the clock of these tests stands still.
        var suggestions = new SuggestionService(
            _db.Repository, _db.Taste, writer, new VerdictMaker(_llm, new Catalog()), description, _db.Ids, new ProcessingSignal(_db.Clock), _events,
            new SuggestionSettings([TimeSpan.Zero]), _db.Clock, NullLogger<SuggestionService>.Instance);
        return new TasteCheckRunner(checks ?? _db.Checks, _db.Taste, description, suggestions, new Catalog(), _events, _db.Ids, _db.Clock, NullLogger<TasteCheckRunner>.Instance);
    }

    /// <summary>A rated gist whose TL;DR is its name. Later ones are rated later.</summary>
    private async Task<(Item Item, Rating Rating)> RatedAsync(string name, Verdict verdict = Verdict.Skip, bool additions = true)
    {
        _db.Clock.Advance(TimeSpan.FromSeconds(1));
        var now = _db.Clock.GetUtcNow();
        var video = _db.NextVideoId();
        var item = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", now);
        item.Claim("w", now.AddMinutes(5), now);
        item.BeginSummarising(now);
        item.Complete(now);
        await _db.Repository.AddAsync(item, Ct);
        await _db.Repository.SaveTranscriptAsync(Transcript.Create(item.Id, "en", TranscriptKind.Human, [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, "spoken words"))]), Ct);
        await _db.Repository.SaveGistAsync(
            Gist.Create(item.Id, "en", name, "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], additions ? [] : null, "p", "m", now, 600), Ct);
        var rating = Rating.Create(_db.Ids.NewId(), item.Id, verdict, null, now);
        await _db.Taste.SaveRatingAsync(rating, isNew: true, Ct);
        return (item, rating);
    }

    private async Task<TasteCheck> EndedAsync()
    {
        var deadline = DateTime.UtcNow + Wait;
        while (_runner.RunningId is not null)
        {
            Assert.True(DateTime.UtcNow < deadline, "The check did not end.");
            await Task.Delay(10, Ct);
        }

        return (await _db.Checks.ListAsync(Ct))[0];
    }

    private async Task UntilCallsAsync(int count)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (_llm.Requests.Count < count)
        {
            Assert.True(DateTime.UtcNow < deadline, $"There were only {_llm.Requests.Count} calls.");
            await Task.Delay(10, Ct);
        }
    }

    private static VerdictOutput Answer(string verdict) => new("Because.", verdict, [], false);

    [Fact]
    public async Task Each_gist_is_judged_twice_and_its_own_rating_is_never_given()
    {
        var (_, first) = await RatedAsync("FIRST", Verdict.Watch);
        var (_, second) = await RatedAsync("SECOND");
        await _db.Taste.SaveDescriptionAsync(TasteDescription.Create("Only proofs.", TasteText.Default, _db.Clock.GetUtcNow()), Ct);
        _llm.JudgesBy = r => Answer(r.SystemPrompt.Contains("Only proofs.", StringComparison.Ordinal) ? "skip" : "watch");

        Assert.Equal(CheckStart.Started, await _runner.TryStartAsync(Ct));
        var check = await EndedAsync();

        Assert.Equal((TasteCheckState.Finished, 2, 2, "main", "model-verdict", TasteText.HashOf("Only proofs.")), (check.State, check.Total, check.Done, check.Provider, check.Model, check.TasteHash));
        Assert.Equal((400, 200), (check.InputTokens, check.OutputTokens)); // four fake calls of 100 and 50
        Assert.Equal(4, _llm.Requests.Count);
        Assert.All(_llm.Requests, r => Assert.Equal((check.Id, "verdict"), (r.CheckId, r.Task)));
        foreach (var (byDefault, byOwner) in new[] { (_llm.Requests[0], _llm.Requests[1]), (_llm.Requests[2], _llm.Requests[3]) })
        {
            Assert.DoesNotContain("Only proofs.", byDefault.SystemPrompt);
            Assert.DoesNotContain("Ratings:", byDefault.UserContent);
            Assert.Contains("Only proofs.", byOwner.SystemPrompt);
        }

        // The newest rating is judged first. Its ratings part has the other one only.
        Assert.Contains("- watch: length unknown. FIRST", _llm.Requests[1].UserContent);
        Assert.DoesNotContain("- skip", _llm.Requests[1].UserContent);
        Assert.Contains("- skip: length unknown. SECOND", _llm.Requests[3].UserContent);
        var results = await _db.Checks.GetResultsAsync(check.Id, Ct);
        Assert.Equal([(second.Id, Verdict.Skip, Verdict.Watch, Verdict.Skip), (first.Id, Verdict.Watch, Verdict.Watch, Verdict.Skip)],
            results.Select(r => (r.RatingId, r.OwnersVerdict, r.DefaultVerdict!.Value, r.CurrentVerdict!.Value)));
        Assert.Equal(3, _events.Changes.Count(c => c == new ItemChange(check.Id, ItemChangeKind.CheckProgress)));
    }

    [Fact]
    public async Task Nothing_else_changes_except_that_a_missing_list_is_written_once_also_for_a_deleted_gist()
    {
        var (there, _) = await RatedAsync("THERE", additions: false);
        var (deleted, _) = await RatedAsync("DELETED", additions: false);
        await _db.Taste.RemoveKeepingRatingAsync(deleted.Id, _db.Clock.GetUtcNow(), Ct);
        var ratings = await _db.Taste.ListRatingIdsAsync(Ct);
        _llm.Returns(new AdditionsOutput([new(300, "of the deleted one", "substance")])).Returns(new AdditionsOutput([]));

        await _runner.TryStartAsync(Ct);
        await EndedAsync();

        Assert.Equal(["additions", "verdict", "verdict", "additions", "verdict", "verdict"], _llm.Requests.Select(r => r.Task));
        Assert.Equal("of the deleted one", Assert.Single((await _db.Repository.GetGistAsync(deleted.Id, Ct))!.Additions!).What);
        Assert.Empty((await _db.Repository.GetGistAsync(there.Id, Ct))!.Additions!);
        Assert.Null(await _db.Taste.GetSuggestionAsync(there.Id, Ct));
        Assert.Equal(ratings, await _db.Taste.ListRatingIdsAsync(Ct));

        await _runner.TryStartAsync(Ct);
        await EndedAsync();

        Assert.Equal(10, _llm.Requests.Count);
        Assert.DoesNotContain("additions", _llm.Requests.Skip(6).Select(r => r.Task));
    }

    [Fact]
    public async Task A_temporary_error_is_tried_again_and_then_the_gist_has_failed_and_the_check_goes_on()
    {
        await RatedAsync("SECOND");
        await RatedAsync("FIRST");
        await RatedAsync("NONE");
        _llm.FailsVerdict(LlmErrorKind.Unavailable, times: 2)           // NONE: both tries
            .FailsVerdict(LlmErrorKind.Unavailable).ReturnsVerdict("skip").ReturnsVerdict("skip"); // FIRST: the second try works

        await _runner.TryStartAsync(Ct);
        var check = await EndedAsync();

        Assert.Equal((TasteCheckState.Finished, 3), (check.State, check.Done));
        Assert.Equal([true, false, false], (await _db.Checks.GetResultsAsync(check.Id, Ct)).Select(r => r.Failed));
        Assert.Equal(2 + 3 + 2, _llm.Requests.Count);
    }

    [Fact]
    public async Task An_unexpected_error_fails_one_gist_only()
    {
        await RatedAsync("FINE");
        await RatedAsync("BROKEN", additions: false); // the fake has no answer for its list, and throws

        await _runner.TryStartAsync(Ct);
        var check = await EndedAsync();

        Assert.Equal(TasteCheckState.Finished, check.State);
        Assert.Equal([true, false], (await _db.Checks.GetResultsAsync(check.Id, Ct)).Select(r => r.Failed));
    }

    [Fact]
    public async Task Only_one_check_runs_and_it_can_be_stopped_in_the_middle_of_a_call()
    {
        await RatedAsync("SECOND", additions: false);
        await RatedAsync("FIRST", additions: false);
        _llm.Returns(new AdditionsOutput([])).Returns(new AdditionsOutput([])).ReturnsVerdict("skip").ReturnsVerdict("skip").ReturnsVerdictAfter(_gate, "skip", "Too late.");
        await _runner.TryStartAsync(Ct);
        await UntilCallsAsync(5);

        Assert.Equal(CheckStart.AlreadyRunning, await _runner.TryStartAsync(Ct));
        await _runner.StopCheckAsync(Ct);

        Assert.Null(_runner.RunningId);
        var check = Assert.Single(await _db.Checks.ListAsync(Ct));
        Assert.Equal((TasteCheckState.Stopped, 1, 400), (check.State, check.Done, check.InputTokens));
        Assert.All(await _db.Taste.ListRatedAsync(null, Ct), r => Assert.NotNull(r.Gist.Additions)); // lists that were written stay
        await _runner.StopCheckAsync(Ct); // none is running: nothing to do
        Assert.Equal(CheckStart.Started, await _runner.TryStartAsync(Ct));
        Assert.Equal(TasteCheckState.Finished, (await EndedAsync()).State);
    }

    [Fact]
    public async Task Without_ratings_there_is_nothing_to_start()
    {
        Assert.Equal(CheckStart.NothingRated, await _runner.TryStartAsync(Ct));
        Assert.Empty(await _db.Checks.ListAsync(Ct));
    }

    [Fact]
    public async Task A_rating_that_is_removed_meanwhile_is_neither_judged_nor_learned_from()
    {
        var (_, last) = await RatedAsync("LAST");
        await RatedAsync("MIDDLE");
        await RatedAsync("FIRST");
        _llm.ReturnsVerdictAfter(_gate, "skip", "Slow.");
        await _runner.TryStartAsync(Ct);
        await UntilCallsAsync(1);
        await _db.Taste.ForgetRatingAsync(last.Id, Ct);
        _gate.Set();

        var check = await EndedAsync();

        Assert.Equal((TasteCheckState.Finished, 3), (check.State, check.Done));
        Assert.Equal(4, _llm.Requests.Count);
        Assert.DoesNotContain("LAST", _llm.Requests[3].UserContent);
        Assert.Equal(2, (await _db.Checks.GetResultsAsync(check.Id, Ct)).Count);
    }

    [Fact]
    public async Task Forgetting_all_ratings_ends_the_check_and_leaves_nothing_of_it()
    {
        await RatedAsync("SECOND");
        await RatedAsync("FIRST");
        _llm.ReturnsVerdictAfter(_gate, "skip", "Slow.");
        await _runner.TryStartAsync(Ct);
        await UntilCallsAsync(1);
        await _db.Taste.ForgetAllRatingsAsync(Ct);
        _gate.Set();
        await _runner.StopCheckAsync(Ct);

        Assert.Null(_runner.RunningId);
        Assert.Empty(await _db.Checks.ListAsync(Ct));
        Assert.InRange(_llm.Requests.Count, 1, 2);
    }

    [Fact]
    public async Task When_the_app_stops_the_check_is_interrupted_and_after_a_crash_at_the_next_start()
    {
        await RatedAsync("FIRST");
        _llm.ReturnsVerdictAfter(_gate, "skip", "Too late.");
        await _runner.TryStartAsync(Ct);
        await UntilCallsAsync(1);

        await _runner.StopAsync(Ct);

        Assert.Equal(TasteCheckState.Interrupted, Assert.Single(await _db.Checks.ListAsync(Ct)).State);
        await _db.Checks.AddAsync(TasteCheck.Start(_db.Ids.NewId(), 1, "main", "m", "h", _db.Clock.GetUtcNow()), Ct); // as a crash leaves it
        using var next = Runner();
        await next.StartAsync(Ct);
        Assert.Equal(TasteCheckState.Interrupted, Assert.Single(await _db.Checks.ListAsync(Ct)).State);
        await next.StopAsync(Ct);
    }

    [Fact]
    public async Task When_the_results_cannot_be_stored_the_check_ends_and_another_can_start()
    {
        await RatedAsync("FIRST");
        var broken = new BrokenChecks(_db.Checks) { Fails = true };
        using var runner = Runner(broken);
        await runner.StartAsync(Ct);
        await runner.TryStartAsync(Ct);
        await runner.StopCheckAsync(Ct);
        Assert.Null(runner.RunningId);
        Assert.Equal(TasteCheckState.Running, Assert.Single(await _db.Checks.ListAsync(Ct)).State); // not even its end could be stored

        broken.Fails = false;
        Assert.Equal(CheckStart.Started, await runner.TryStartAsync(Ct));
        while (runner.RunningId is not null)
        {
            await Task.Delay(10, Ct);
        }

        Assert.Equal(TasteCheckState.Finished, Assert.Single(await _db.Checks.ListAsync(Ct)).State);
        await runner.StopAsync(Ct);
    }

    private sealed class BrokenChecks(ITasteCheckRepository inner) : ITasteCheckRepository
    {
        public bool Fails { get; set; }

        public Task AddAsync(TasteCheck check, CancellationToken cancellationToken) => inner.AddAsync(check, cancellationToken);

        public Task<IReadOnlyList<TasteCheck>> ListAsync(CancellationToken cancellationToken) => inner.ListAsync(cancellationToken);

        public Task<IReadOnlyList<CheckResult>> GetResultsAsync(string checkId, CancellationToken cancellationToken) => inner.GetResultsAsync(checkId, cancellationToken);

        public Task<bool> AddResultAsync(string checkId, CheckResult? result, CancellationToken cancellationToken) =>
            Fails ? throw new InvalidOperationException("The database is down.") : inner.AddResultAsync(checkId, result, cancellationToken);

        public Task EndAsync(string checkId, TasteCheckState state, DateTimeOffset now, CancellationToken cancellationToken) =>
            Fails ? throw new InvalidOperationException("The database is down.") : inner.EndAsync(checkId, state, now, cancellationToken);

        public Task InterruptRunningAsync(DateTimeOffset now, CancellationToken cancellationToken) => inner.InterruptRunningAsync(now, cancellationToken);
    }
}
