using Winnow.Core.Items;
using Winnow.Infrastructure.Tests.Persistence;

namespace Winnow.Infrastructure.Tests.Processing;

/// <summary>Gists to be made again wait in the item table like everything else (005 research R6), on every provider.</summary>
public abstract class ReprocessQueueTests : IAsyncLifetime
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    private PersistenceHarness _db = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => _db = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await _db.DisposeAsync();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTimeOffset Now => _db.Clock.GetUtcNow();

    private async Task<Item> AddAsync(bool pending = true)
    {
        _db.Clock.Advance(TimeSpan.FromMilliseconds(5));
        var video = _db.NextVideoId();
        var item = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", Now);
        item.Claim("w", Now.AddMinutes(5), Now);
        item.BeginSummarising(Now);
        item.Complete(Now);
        await _db.Repository.AddAsync(item, Ct);
        if (pending)
        {
            await AskAsync(item);
        }

        return item;
    }

    private async Task<bool> AskAsync(Item item)
    {
        var copy = await StoredAsync(item);
        copy.RequestReprocessing(Now);
        return await _db.Repository.RequestReprocessingAsync(copy, Ct);
    }

    private async Task<Item> StoredAsync(Item item) => (await _db.Repository.GetAsync(item.Id, Ct))!;

    private Task<Item?> ClaimAsync(string worker) => _db.Queue.ClaimNextReprocessingAsync(worker, Lease, Ct);

    [Fact]
    public async Task Only_what_was_asked_for_is_claimed_and_the_first_goes_first()
    {
        await AddAsync(pending: false);
        var first = await AddAsync();
        var second = await AddAsync();

        Assert.Equal(first.Id, (await ClaimAsync("w1"))!.Id);
        Assert.Equal(second.Id, (await ClaimAsync("w2"))!.Id);
        Assert.Null(await ClaimAsync("w3"));

        var stored = await StoredAsync(first);
        Assert.Equal(("w1", Now + Lease, true), (stored.LeaseOwner, stored.LeaseExpiresAt, stored.IsReprocessing));
        Assert.Null(await _db.Queue.ClaimNextAsync("w4", Lease, Ct));
        Assert.Null(await _db.Queue.ClaimNextSuggestionAsync("w4", Lease, Ct));
    }

    [Fact]
    public async Task Exactly_one_of_many_workers_gets_it()
    {
        await AddAsync();

        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(n => Task.Run(() => ClaimAsync($"w{n}"))));

        Assert.Single(claims, c => c is not null);
    }

    [Fact]
    public async Task It_waits_until_a_pending_suggestion_is_there()
    {
        var item = await AddAsync(pending: false);
        var asked = await StoredAsync(item);
        asked.RequestSuggestion(Now);
        await _db.Repository.UpdateAsync(asked, Ct);
        await AskAsync(item);

        Assert.Null(await ClaimAsync("w1"));
        var making = (await _db.Queue.ClaimNextSuggestionAsync("w1", Lease, Ct))!;
        Assert.Null(await ClaimAsync("w2"));

        making.FinishSuggestion(true, Now);
        await _db.Repository.UpdateAsync(making, Ct);
        Assert.Equal(item.Id, (await ClaimAsync("w2"))!.Id);
    }

    [Fact]
    public async Task After_a_temporary_failure_it_is_claimed_again_when_its_time_has_come()
    {
        await AddAsync();
        var claimed = (await ClaimAsync("w1"))!;
        claimed.ReprocessLater(Now.AddSeconds(30), Now);
        Assert.True(await _db.Repository.SaveReprocessingAsync(claimed, "w1", Ct));

        Assert.Null(await ClaimAsync("w1"));
        Assert.Equal(Now.AddSeconds(30), await _db.Queue.GetNextDueAtAsync(Now, Ct));
        _db.Clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Null(await _db.Queue.GetNextDueAtAsync(Now, Ct));

        var again = (await ClaimAsync("w1"))!;
        Assert.Equal((1, true), (again.ReprocessAttempts, again.IsReprocessing));
    }

    [Fact]
    public async Task The_next_time_to_look_is_the_earliest_of_all_kinds_of_work()
    {
        var video = _db.NextVideoId();
        var submitted = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", Now);
        submitted.Claim("w", Now.AddMinutes(5), Now);
        submitted.ScheduleAutomaticRetry(Now.AddSeconds(50), Now);
        await _db.Repository.AddAsync(submitted, Ct);
        await AddAsync();
        await ClaimAsync("w1");
        Assert.Equal(submitted.NextAttemptAt, await _db.Queue.GetNextDueAtAsync(Now, Ct));

        await AddAsync();
        var later = (await ClaimAsync("w2"))!;
        later.ReprocessLater(Now.AddSeconds(20), Now);
        await _db.Repository.SaveReprocessingAsync(later, "w2", Ct);

        Assert.Equal(Now.AddSeconds(20), await _db.Queue.GetNextDueAtAsync(Now, Ct));
    }

    [Fact]
    public async Task Its_lease_is_renewed_and_after_it_expired_somebody_else_takes_over()
    {
        var item = await AddAsync();
        var first = (await ClaimAsync("w1"))!;
        Assert.Equal(Now + Lease, await _db.Queue.GetNextDueAtAsync(Now, Ct));

        Assert.True(await _db.Queue.RenewLeaseAsync(item.Id, "w1", Now.AddMinutes(9), Ct));
        Assert.False(await _db.Queue.RenewLeaseAsync(item.Id, "w2", Now.AddMinutes(9), Ct));
        Assert.Null(await ClaimAsync("w2"));

        _db.Clock.Advance(TimeSpan.FromMinutes(9));
        Assert.Equal("w2", (await ClaimAsync("w2"))!.LeaseOwner);
        Assert.False(await _db.Queue.RenewLeaseAsync(item.Id, "w1", Now.AddMinutes(9), Ct));

        // The one who was too slow can say nothing about it any more.
        first.FailReprocessing(FailureCode.InternalError, Now);
        Assert.False(await _db.Repository.SaveReprocessingAsync(first, "w1", Ct));
        Assert.Equal((ReprocessState.Pending, "w2"), ((await StoredAsync(item)).ReprocessState, (await StoredAsync(item)).LeaseOwner));
    }

    [Fact]
    public async Task After_a_restart_it_is_still_to_be_done_and_free_to_take()
    {
        var item = await AddAsync();
        await ClaimAsync("before");

        Assert.Empty(await _db.Queue.RecoverInterruptedAsync(Ct));

        var stored = await StoredAsync(item);
        Assert.Equal((ItemStatus.Done, ReprocessState.Pending, null), (stored.Status, stored.ReprocessState, stored.LeaseOwner));
        Assert.Equal(item.Id, (await ClaimAsync("after"))!.Id);
    }

    [Fact]
    public async Task A_failure_is_stored_and_asked_for_again()
    {
        var item = await AddAsync();
        var claimed = (await ClaimAsync("w1"))!;
        claimed.FailReprocessing(FailureCode.ProviderInvalidResponse, Now);
        Assert.True(await _db.Repository.SaveReprocessingAsync(claimed, "w1", Ct));

        var stored = await StoredAsync(item);
        Assert.Equal((ReprocessState.Failed, FailureCode.ProviderInvalidResponse, null), (stored.ReprocessState, stored.ReprocessFailure, stored.LeaseOwner));
        Assert.Null(await ClaimAsync("w1"));

        Assert.True(await AskAsync(item));
        Assert.Equal((ReprocessState.Pending, null), ((await StoredAsync(item)).ReprocessState, (await StoredAsync(item)).ReprocessFailure));
    }

    [Fact]
    public async Task Asking_twice_at_the_same_moment_counts_once_and_a_worker_that_has_begun_is_not_disturbed()
    {
        var item = await AddAsync(pending: false);
        var (one, other) = (await StoredAsync(item), await StoredAsync(item));
        one.RequestReprocessing(Now);
        other.RequestReprocessing(Now);

        Assert.True(await _db.Repository.RequestReprocessingAsync(one, Ct));
        await ClaimAsync("w1");
        Assert.False(await _db.Repository.RequestReprocessingAsync(other, Ct));

        Assert.True((await StoredAsync(item)).IsReprocessing);
    }

    /// <summary>"Suggest again" and the end of a suggestion write the item as they read it, which can be before somebody asked for the whole gist.</summary>
    [Fact]
    public async Task An_older_copy_of_the_item_undoes_neither_the_request_nor_the_result()
    {
        var item = await AddAsync(pending: false);
        var beforeRequest = await StoredAsync(item);
        await AskAsync(item);
        beforeRequest.RequestSuggestion(Now);
        await _db.Repository.UpdateAsync(beforeRequest, Ct);
        Assert.Equal((ReprocessState.Pending, SuggestionState.Pending), ((await StoredAsync(item)).ReprocessState, (await StoredAsync(item)).SuggestionState));

        var making = (await _db.Queue.ClaimNextSuggestionAsync("w1", Lease, Ct))!;
        making.FinishSuggestion(true, Now);
        await _db.Repository.UpdateAsync(making, Ct);
        var claimed = (await ClaimAsync("w1"))!;
        var beforeResult = await StoredAsync(item);
        claimed.FailReprocessing(FailureCode.InternalError, Now);
        await _db.Repository.SaveReprocessingAsync(claimed, "w1", Ct);
        await _db.Repository.UpdateAsync(beforeResult, Ct);

        Assert.Equal((ReprocessState.Failed, FailureCode.InternalError), ((await StoredAsync(item)).ReprocessState, (await StoredAsync(item)).ReprocessFailure));
    }
}

[Trait("Category", "Persistence")]
public sealed class SqliteReprocessQueueTests : ReprocessQueueTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public sealed class PostgresReprocessQueueTests : ReprocessQueueTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        var connection = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(connection), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(connection!);
    }
}
