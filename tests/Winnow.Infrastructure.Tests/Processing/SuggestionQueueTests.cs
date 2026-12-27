using Microsoft.Extensions.Logging.Abstractions;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Processing;
using Winnow.Infrastructure.Tests.Persistence;

namespace Winnow.Infrastructure.Tests.Processing;

/// <summary>Suggestions to be made again wait in the item table like everything else (003 research R10).</summary>
public sealed class SuggestionQueueTests : IAsyncLifetime
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    private PersistenceHarness _db = null!;

    public async ValueTask InitializeAsync() => _db = await PersistenceHarness.CreateSqliteAsync("wal");

    public async ValueTask DisposeAsync() => await _db.DisposeAsync();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTimeOffset Now => _db.Clock.GetUtcNow();

    private async Task<Item> AddAsync(SuggestionState? finished = null)
    {
        _db.Clock.Advance(TimeSpan.FromMilliseconds(5));
        var video = _db.NextVideoId();
        var item = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", Now);
        if (finished is { } state)
        {
            item.Claim("w", Now.AddMinutes(5), Now);
            item.BeginSummarising(Now);
            item.Complete(Now, state != SuggestionState.Failed);
            if (state == SuggestionState.Pending)
            {
                item.RequestSuggestion(Now);
            }
        }

        await _db.Repository.AddAsync(item, Ct);
        return item;
    }

    private async Task<Item> StoredAsync(Item item) => (await _db.Repository.GetAsync(item.Id, Ct))!;

    [Fact]
    public async Task Only_pending_suggestions_are_claimed_and_the_one_asked_for_first_goes_first()
    {
        await AddAsync();
        await AddAsync(SuggestionState.Ready);
        await AddAsync(SuggestionState.Failed);
        var first = await AddAsync(SuggestionState.Pending);
        var second = await AddAsync(SuggestionState.Pending);

        Assert.Equal(first.Id, (await _db.Queue.ClaimNextSuggestionAsync("w1", Lease, Ct))!.Id);
        Assert.Equal(second.Id, (await _db.Queue.ClaimNextSuggestionAsync("w2", Lease, Ct))!.Id);
        Assert.Null(await _db.Queue.ClaimNextSuggestionAsync("w3", Lease, Ct));

        var stored = await StoredAsync(first);
        Assert.Equal(("w1", Now + Lease), (stored.LeaseOwner, stored.LeaseExpiresAt));
        Assert.True(stored.IsMakingSuggestion);
    }

    [Fact]
    public async Task Exactly_one_of_many_workers_gets_it()
    {
        await AddAsync(SuggestionState.Pending);

        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(n => Task.Run(() => _db.Queue.ClaimNextSuggestionAsync($"w{n}", Lease, Ct))));

        Assert.Single(claims, c => c is not null);
    }

    [Fact]
    public async Task Its_lease_is_renewed_and_after_it_expired_somebody_else_takes_over()
    {
        var item = await AddAsync(SuggestionState.Pending);
        await _db.Queue.ClaimNextSuggestionAsync("w1", Lease, Ct);
        Assert.Equal(Now + Lease, await _db.Queue.GetNextDueAtAsync(Now, Ct));

        Assert.True(await _db.Queue.RenewLeaseAsync(item.Id, "w1", Now.AddMinutes(9), Ct));
        Assert.False(await _db.Queue.RenewLeaseAsync(item.Id, "w2", Now.AddMinutes(9), Ct));
        Assert.Null(await _db.Queue.ClaimNextSuggestionAsync("w2", Lease, Ct));

        _db.Clock.Advance(TimeSpan.FromMinutes(9));
        Assert.Equal("w2", (await _db.Queue.ClaimNextSuggestionAsync("w2", Lease, Ct))!.LeaseOwner);
        Assert.False(await _db.Queue.RenewLeaseAsync(item.Id, "w1", Now.AddMinutes(9), Ct));
    }

    [Fact]
    public async Task After_a_restart_it_is_still_pending_and_free_to_take()
    {
        var item = await AddAsync(SuggestionState.Pending);
        await _db.Queue.ClaimNextSuggestionAsync("before", Lease, Ct);

        Assert.Empty(await _db.Queue.RecoverInterruptedAsync(Ct));

        var stored = await StoredAsync(item);
        Assert.Equal((ItemStatus.Done, SuggestionState.Pending), (stored.Status, stored.SuggestionState));
        Assert.Null(stored.LeaseOwner);
        Assert.Equal(item.Id, (await _db.Queue.ClaimNextSuggestionAsync("after", Lease, Ct))!.Id);
    }

    /// <summary>Holds the work on a suggestion until the test lets it go or it is cancelled.</summary>
    private sealed class SlowProcessor(IItemRepository repository, TimeProvider clock) : IItemProcessor
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<bool> Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<string> Order { get; } = [];

        public async Task ProcessAsync(Item item, CancellationToken cancellationToken)
        {
            Order.Add("item");
            item.BeginSummarising(clock.GetUtcNow());
            item.Complete(clock.GetUtcNow());
            await repository.UpdateAsync(item, cancellationToken);
        }

        public Task ReprocessAsync(Item item, CancellationToken cancellationToken) => throw new NotSupportedException();

        public async Task SuggestAgainAsync(Item item, CancellationToken cancellationToken)
        {
            Order.Add("suggestion");
            Started.TrySetResult();
            try
            {
                await Release.Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Cancelled.TrySetResult(true);
                throw;
            }

            item.FinishSuggestion(true, clock.GetUtcNow());
            await repository.UpdateAsync(item, cancellationToken);
        }
    }

    private ProcessingWorker Worker(SlowProcessor processor, ProcessingCancellationRegistry? registry = null) => new(
        "worker-1", _db.Queue, processor, new ProcessingSignal(_db.Clock), new WinnowOptions { LeaseMinutes = 6 }, _db.Clock, NullLogger<ProcessingWorker>.Instance, registry);

    private async Task UntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "It took too long.");
            await Task.Delay(20, Ct);
        }
    }

    [Fact]
    public async Task A_worker_makes_a_pending_suggestion_before_it_starts_on_a_new_item_and_keeps_its_lease_meanwhile()
    {
        var newItem = await AddAsync();
        var finished = await AddAsync(SuggestionState.Pending);
        var processor = new SlowProcessor(_db.Repository, _db.Clock);
        using var worker = Worker(processor);

        await worker.StartAsync(Ct);
        await processor.Started.Task.WaitAsync(Wait, Ct);
        var expires = (await StoredAsync(finished)).LeaseExpiresAt;
        _db.Clock.Advance(TimeSpan.FromMinutes(2));
        await UntilAsync(async () => (await StoredAsync(finished)).LeaseExpiresAt > expires);
        processor.Release.SetResult();
        await UntilAsync(async () => (await StoredAsync(newItem)).Status == ItemStatus.Done);
        await worker.StopAsync(Ct);

        Assert.Equal(["suggestion", "item"], processor.Order);
        Assert.Equal(SuggestionState.Ready, (await StoredAsync(finished)).SuggestionState);
    }

    [Fact]
    public async Task Deleting_the_item_stops_the_work_on_its_suggestion()
    {
        var item = await AddAsync(SuggestionState.Pending);
        var registry = new ProcessingCancellationRegistry();
        var processor = new SlowProcessor(_db.Repository, _db.Clock);
        using var worker = Worker(processor, registry);
        await worker.StartAsync(Ct);
        await processor.Started.Task.WaitAsync(Wait, Ct);

        Assert.True(await new DeleteService(_db.Repository, _db.Taste, registry, new Winnow.TestSupport.RecordingItemEvents(), _db.Clock).DeleteAsync(item.Id, false, Ct));

        Assert.True(await processor.Cancelled.Task.WaitAsync(Wait, Ct));
        await worker.StopAsync(Ct);
    }
}
