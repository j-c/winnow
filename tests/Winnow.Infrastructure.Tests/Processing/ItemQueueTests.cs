using Winnow.Core.Items;
using Winnow.Infrastructure.Tests.Persistence;

namespace Winnow.Infrastructure.Tests.Processing;

/// <summary>The durable queue, run on every persistence provider (FR-009a, research R6).</summary>
public abstract class ItemQueueTests : IAsyncLifetime
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    protected PersistenceHarness H { get; private set; } = null!;

    protected abstract Task<PersistenceHarness> CreateHarnessAsync();

    public async ValueTask InitializeAsync() => H = await CreateHarnessAsync();

    public async ValueTask DisposeAsync() => await H.DisposeAsync();

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Item> QueueItemAsync()
    {
        H.Clock.Advance(TimeSpan.FromMilliseconds(5));
        var video = H.NextVideoId();
        var item = Item.Create(H.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", H.Clock.GetUtcNow());
        await H.Repository.AddAsync(item, Ct);
        return item;
    }

    [Fact]
    public async Task Two_workers_racing_for_one_item_exactly_one_claims_it()
    {
        await QueueItemAsync();

        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(n => Task.Run(() => H.Queue.ClaimNextAsync($"worker-{n}", Lease, Ct), Ct)));

        var winner = Assert.Single(claims, c => c is not null);
        Assert.Equal(ItemStatus.FetchingCaptions, winner!.Status);
        var stored = await H.Repository.GetAsync(winner.Id, Ct);
        Assert.Equal(winner.LeaseOwner, stored!.LeaseOwner);
        Assert.Equal(ItemStatus.FetchingCaptions, stored.Status);
    }

    [Fact]
    public async Task Several_workers_each_get_a_different_item()
    {
        for (var i = 0; i < 4; i++)
        {
            await QueueItemAsync();
        }

        var claims = await Task.WhenAll(Enumerable.Range(0, 4).Select(n => Task.Run(() => H.Queue.ClaimNextAsync($"worker-{n}", Lease, Ct), Ct)));

        Assert.All(claims, Assert.NotNull);
        Assert.Equal(4, claims.Select(c => c!.Id).Distinct().Count());
    }

    [Fact]
    public async Task The_oldest_item_is_claimed_first()
    {
        var first = await QueueItemAsync();
        await QueueItemAsync();

        var claimed = await H.Queue.ClaimNextAsync("worker-1", Lease, Ct);

        Assert.Equal(first.Id, claimed!.Id);
    }

    [Fact]
    public async Task A_claimed_item_is_not_claimed_again_until_its_lease_expires_and_then_it_is_taken_over()
    {
        var item = await QueueItemAsync();
        await H.Queue.ClaimNextAsync("worker-1", Lease, Ct);

        Assert.Null(await H.Queue.ClaimNextAsync("worker-2", Lease, Ct));

        H.Clock.Advance(Lease + TimeSpan.FromSeconds(1));
        var taken = await H.Queue.ClaimNextAsync("worker-2", Lease, Ct);

        Assert.Equal(item.Id, taken!.Id);
        Assert.Equal("worker-2", taken.LeaseOwner);
        Assert.Equal(0, taken.Attempts);
    }

    [Fact]
    public async Task Startup_recovery_requeues_items_left_in_progress_without_counting_an_attempt()
    {
        var item = await QueueItemAsync();
        var other = await QueueItemAsync();
        await H.Queue.ClaimNextAsync("worker-1", Lease, Ct);

        var recovered = await H.Queue.RecoverInterruptedAsync(Ct);

        Assert.Equal([item.Id], recovered);
        var stored = await H.Repository.GetAsync(item.Id, Ct);
        Assert.Equal(ItemStatus.Queued, stored!.Status);
        Assert.Null(stored.LeaseOwner);
        Assert.Null(stored.LeaseExpiresAt);
        Assert.Equal(0, stored.Attempts);
        Assert.Equal(ItemStatus.Queued, (await H.Repository.GetAsync(other.Id, Ct))!.Status);
        Assert.Equal(item.Id, (await H.Queue.ClaimNextAsync("worker-2", Lease, Ct))!.Id);
    }

    [Fact]
    public async Task Startup_recovery_with_nothing_in_progress_does_nothing()
    {
        await QueueItemAsync();

        Assert.Empty(await H.Queue.RecoverInterruptedAsync(Ct));
    }

    [Fact]
    public async Task An_item_waiting_for_its_next_attempt_is_not_claimed_until_then()
    {
        await QueueItemAsync();
        var claimed = (await H.Queue.ClaimNextAsync("worker-1", Lease, Ct))!;
        var retryAt = H.Clock.GetUtcNow().AddSeconds(30);
        claimed.ScheduleAutomaticRetry(retryAt, H.Clock.GetUtcNow());
        await H.Repository.UpdateAsync(claimed, Ct);

        Assert.Null(await H.Queue.ClaimNextAsync("worker-1", Lease, Ct));
        Assert.Equal(retryAt, await H.Queue.GetNextDueAtAsync(H.Clock.GetUtcNow(), Ct));

        H.Clock.Advance(TimeSpan.FromSeconds(31));
        var again = await H.Queue.ClaimNextAsync("worker-1", Lease, Ct);

        Assert.Equal(claimed.Id, again!.Id);
        Assert.Equal(1, again.Attempts);
    }

    [Fact]
    public async Task The_next_due_time_is_the_earlier_of_a_backoff_and_a_lease_expiry()
    {
        Assert.Null(await H.Queue.GetNextDueAtAsync(H.Clock.GetUtcNow(), Ct));
        await QueueItemAsync();
        await QueueItemAsync();
        var retrying = (await H.Queue.ClaimNextAsync("worker-1", TimeSpan.FromMinutes(20), Ct))!;
        var backoffEnds = H.Clock.GetUtcNow().AddMinutes(10);
        retrying.ScheduleAutomaticRetry(backoffEnds, H.Clock.GetUtcNow());
        await H.Repository.UpdateAsync(retrying, Ct);
        var leased = (await H.Queue.ClaimNextAsync("worker-2", TimeSpan.FromMinutes(5), Ct))!;

        Assert.Equal(leased.LeaseExpiresAt, await H.Queue.GetNextDueAtAsync(H.Clock.GetUtcNow(), Ct));

        H.Clock.Advance(TimeSpan.FromMinutes(6));
        await H.Queue.ClaimNextAsync("worker-3", TimeSpan.FromMinutes(60), Ct); // takes over the expired lease
        Assert.Equal(backoffEnds, await H.Queue.GetNextDueAtAsync(H.Clock.GetUtcNow(), Ct));
    }

    [Fact]
    public async Task The_owner_can_renew_its_lease_and_nobody_else_can()
    {
        var item = await QueueItemAsync();
        await H.Queue.ClaimNextAsync("worker-1", Lease, Ct);
        var later = H.Clock.GetUtcNow().AddMinutes(30);

        Assert.False(await H.Queue.RenewLeaseAsync(item.Id, "worker-2", later, Ct));
        Assert.True(await H.Queue.RenewLeaseAsync(item.Id, "worker-1", later, Ct));

        Assert.Equal(later, (await H.Repository.GetAsync(item.Id, Ct))!.LeaseExpiresAt);
    }

    [Fact]
    public async Task A_lease_cannot_be_renewed_once_the_item_is_finished_or_gone()
    {
        var item = await QueueItemAsync();
        var claimed = (await H.Queue.ClaimNextAsync("worker-1", Lease, Ct))!;
        claimed.Fail(FailureCode.NoCaptions, "none", H.Clock.GetUtcNow());
        await H.Repository.UpdateAsync(claimed, Ct);

        Assert.False(await H.Queue.RenewLeaseAsync(item.Id, "worker-1", H.Clock.GetUtcNow().AddMinutes(30), Ct));
        Assert.False(await H.Queue.RenewLeaseAsync("does-not-exist", "worker-1", H.Clock.GetUtcNow().AddMinutes(30), Ct));
    }
}

[Trait("Category", "Persistence")]
public class SqliteWalItemQueueTests : ItemQueueTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");
}

[Trait("Category", "Persistence")]
public class SqliteDeleteJournalItemQueueTests : ItemQueueTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("delete");
}

[Trait("Category", "Persistence")]
public class PostgresItemQueueTests : ItemQueueTests
{
    private static readonly string? ConnectionString = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");

    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        Assert.SkipWhen(string.IsNullOrWhiteSpace(ConnectionString), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(ConnectionString!);
    }
}
