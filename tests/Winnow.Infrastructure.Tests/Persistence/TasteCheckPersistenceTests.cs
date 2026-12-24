using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Taste;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>Checks of the owner's taste (003 FR-033, data-model.md), on every provider.</summary>
public abstract class TasteCheckPersistenceTests : IAsyncLifetime
{
    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => H = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    private DateTimeOffset Now => H.Clock.GetUtcNow();

    private async Task<RatedItem> RatedAsync()
    {
        H.Clock.Advance(TimeSpan.FromSeconds(1));
        var video = H.NextVideoId();
        var item = Item.Create(H.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", Now);
        item.Claim("w", Now.AddMinutes(5), Now);
        item.BeginSummarising(Now);
        item.Complete(Now);
        await H.Repository.AddAsync(item, default);
        await H.Repository.SaveGistAsync(Gist.Create(item.Id, "en", "tldr", "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], [], "p", "m", Now, 600), default);
        var rating = Rating.Create(H.Ids.NewId(), item.Id, Verdict.Skip, null, Now);
        await H.Taste.SaveRatingAsync(rating, isNew: true, default);
        return (await H.Taste.ListRatedAsync([rating.Id], default)).Single();
    }

    private async Task<TasteCheck> StartAsync(int total = 2)
    {
        H.Clock.Advance(TimeSpan.FromSeconds(1));
        var check = TasteCheck.Start(H.Ids.NewId(), total, "main", "model", TasteText.HashOf("x"), Now);
        await H.Checks.AddAsync(check, default);
        return check;
    }

    private static CheckResult Result(TasteCheck check, RatedItem rated) => CheckResult.Of(
        check.Id, rated, new Judgement(new VerdictDraft(Verdict.Watch, "r", false, [], "p", "m"), new VerdictDraft(Verdict.Skip, "r", true, [], "p", "m")));

    private Task RecordAsync(string? checkId, int? input, int? output) => H.Recorder.RecordAsync(
        new LlmCallRecord { Id = H.Ids.NewId(), CheckId = checkId, Task = "verdict", Provider = "p", Model = "m", InputTokens = input, OutputTokens = output, LatencyMs = 1, Outcome = LlmCallOutcome.Success, CreatedAt = Now }, default);

    [Fact]
    public async Task A_check_counts_what_is_done_keeps_its_results_newest_rating_first_and_sums_up_its_own_calls()
    {
        var older = await RatedAsync();
        var newer = await RatedAsync();
        var check = await StartAsync();
        await RecordAsync(check.Id, 100, 10);
        await RecordAsync(check.Id, 200, null);
        await RecordAsync(null, 5000, 5000);

        Assert.True(await H.Checks.AddResultAsync(check.Id, Result(check, older), default));
        Assert.True(await H.Checks.AddResultAsync(check.Id, CheckResult.Of(check.Id, newer, null), default));
        await H.Checks.EndAsync(check.Id, TasteCheckState.Finished, Now.AddMinutes(1), default);

        var stored = Assert.Single(await H.Checks.ListAsync(default));
        Assert.Equal((TasteCheckState.Finished, 2, 2, 300, 10, Now.AddMinutes(1)), (stored.State, stored.Total, stored.Done, stored.InputTokens, stored.OutputTokens, stored.EndedAt));
        Assert.Equal(("main", "model", TasteText.HashOf("x")), (stored.Provider, stored.Model, stored.TasteHash));
        var results = await H.Checks.GetResultsAsync(check.Id, default);
        Assert.Equal([newer.Rating.Id, older.Rating.Id], results.Select(r => r.RatingId));
        Assert.True(results[0].Failed);
        Assert.Equivalent(Result(check, older), results[1], strict: true);
    }

    [Fact]
    public async Task A_result_goes_away_with_its_rating_and_all_checks_with_all_ratings()
    {
        var first = await RatedAsync();
        var second = await RatedAsync();
        var check = await StartAsync();
        await RecordAsync(check.Id, 100, 10);
        await H.Checks.AddResultAsync(check.Id, Result(check, first), default);

        await H.Taste.ForgetRatingAsync(first.Rating.Id, default);

        Assert.Empty(await H.Checks.GetResultsAsync(check.Id, default));
        Assert.True(await H.Checks.AddResultAsync(check.Id, Result(check, first), default)); // removed while it was judged
        Assert.Empty(await H.Checks.GetResultsAsync(check.Id, default));

        await H.Taste.ForgetAllRatingsAsync(default);

        Assert.Empty(await H.Checks.ListAsync(default));
        Assert.False(await H.Checks.AddResultAsync(check.Id, Result(check, second), default));
        await H.Checks.EndAsync(check.Id, TasteCheckState.Stopped, Now, default);
        await using var db = await H.Factory.CreateDbContextAsync();
        Assert.Null((await db.LlmCalls.SingleAsync()).CheckId); // the usage itself is history and stays
    }

    [Fact]
    public async Task Only_the_latest_finished_check_is_kept_with_the_one_after_it_that_was_not_finished()
    {
        var first = await StartAsync();
        await H.Checks.EndAsync(first.Id, TasteCheckState.Finished, Now, default);
        var stopped = await StartAsync();
        await H.Checks.EndAsync(stopped.Id, TasteCheckState.Stopped, Now, default);
        Assert.Equal([stopped.Id, first.Id], (await H.Checks.ListAsync(default)).Select(c => c.Id));

        var second = await StartAsync();
        Assert.Equal([second.Id, first.Id], (await H.Checks.ListAsync(default)).Select(c => c.Id));
        await H.Checks.EndAsync(second.Id, TasteCheckState.Finished, Now, default);

        Assert.Equal([second.Id], (await H.Checks.ListAsync(default)).Select(c => c.Id));
    }

    [Fact]
    public async Task What_a_previous_run_left_running_is_interrupted_with_the_tokens_it_took()
    {
        var finished = await StartAsync();
        await H.Checks.EndAsync(finished.Id, TasteCheckState.Finished, Now, default);
        var left = await StartAsync();
        await RecordAsync(left.Id, 100, 10);

        await H.Checks.InterruptRunningAsync(Now, default);

        var checks = await H.Checks.ListAsync(default);
        Assert.Equal([TasteCheckState.Interrupted, TasteCheckState.Finished], checks.Select(c => c.State));
        Assert.Equal((100, 10), (checks[0].InputTokens, checks[0].OutputTokens));
    }

    [Fact]
    public async Task A_call_that_ends_after_its_check_was_deleted_is_still_recorded()
    {
        await RecordAsync(H.Ids.NewId(), 100, 10);

        await using var db = await H.Factory.CreateDbContextAsync();
        var call = await db.LlmCalls.SingleAsync();
        Assert.Equal((null, 100), (call.CheckId, call.InputTokens));
    }
}

[Trait("Category", "Persistence")]
public class SqliteTasteCheckPersistenceTests : TasteCheckPersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public class PostgresTasteCheckPersistenceTests : TasteCheckPersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
