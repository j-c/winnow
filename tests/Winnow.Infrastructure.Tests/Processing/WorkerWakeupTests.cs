using Microsoft.Extensions.Logging.Abstractions;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Processing;
using Winnow.Infrastructure.Tests.Persistence;

namespace Winnow.Infrastructure.Tests.Processing;

public sealed class WorkerWakeupTests : IAsyncLifetime
{
    private PersistenceHarness _db = null!;
    private ProcessingSignal _signal = null!;
    private RecordingProcessor _processor = null!;

    public async ValueTask InitializeAsync()
    {
        _db = await PersistenceHarness.CreateSqliteAsync("wal");
        _signal = new ProcessingSignal(_db.Clock);
        _processor = new RecordingProcessor(_db.Repository, _db.Clock);
    }

    public async ValueTask DisposeAsync() => await _db.DisposeAsync();

    private sealed class RecordingProcessor(IItemRepository repository, TimeProvider clock) : IItemProcessor
    {
        private readonly List<string> _processed = [];

        public IReadOnlyList<string> Processed
        {
            get
            {
                lock (_processed)
                {
                    return [.. _processed];
                }
            }
        }

        public async Task ProcessAsync(Item item, CancellationToken cancellationToken)
        {
            item.BeginSummarising(clock.GetUtcNow());
            item.Complete(clock.GetUtcNow());
            await repository.UpdateAsync(item, cancellationToken);
            lock (_processed)
            {
                _processed.Add(item.Id);
            }
        }

        public async Task SuggestAgainAsync(Item item, CancellationToken cancellationToken)
        {
            item.FinishSuggestion(made: true, clock.GetUtcNow());
            await repository.UpdateAsync(item, cancellationToken);
            lock (_processed)
            {
                _processed.Add("again " + item.Id);
            }
        }

        public async Task ReprocessAsync(Item item, CancellationToken cancellationToken)
        {
            item.FailReprocessing(FailureCode.InternalError, clock.GetUtcNow());
            await repository.SaveReprocessingAsync(item, "worker-test", cancellationToken);
            lock (_processed)
            {
                _processed.Add("whole " + item.Id);
            }
        }
    }

    /// <param name="passes">Happens once, after the worker found nothing to do and before it asks how long it can sleep.</param>
    private sealed class FlakyQueue(IItemQueue inner, int failures, Action? passes = null) : IItemQueue
    {
        private int _remaining = failures;

        public Task<Item?> ClaimNextAsync(string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken) =>
            Interlocked.Decrement(ref _remaining) >= 0 ? throw new InvalidOperationException("database is down") : inner.ClaimNextAsync(workerId, leaseDuration, cancellationToken);

        public Task<Item?> ClaimNextSuggestionAsync(string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken) =>
            inner.ClaimNextSuggestionAsync(workerId, leaseDuration, cancellationToken);

        public Task<Item?> ClaimNextReprocessingAsync(string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken) =>
            inner.ClaimNextReprocessingAsync(workerId, leaseDuration, cancellationToken);

        public Task<DateTimeOffset?> GetNextDueAtAsync(DateTimeOffset after, CancellationToken cancellationToken)
        {
            Interlocked.Exchange(ref passes, null)?.Invoke();
            return inner.GetNextDueAtAsync(after, cancellationToken);
        }

        public Task<bool> RenewLeaseAsync(string itemId, string workerId, DateTimeOffset leaseExpiresAt, CancellationToken cancellationToken) =>
            inner.RenewLeaseAsync(itemId, workerId, leaseExpiresAt, cancellationToken);

        public Task<IReadOnlyList<string>> RecoverInterruptedAsync(CancellationToken cancellationToken) => inner.RecoverInterruptedAsync(cancellationToken);
    }

    private ProcessingWorker Worker(IItemQueue? queue = null) =>
        new("worker-test", queue ?? _db.Queue, _processor, _signal, new WinnowOptions { LeaseMinutes = 15 }, _db.Clock, NullLogger<ProcessingWorker>.Instance);

    private async Task<Item> AddQueuedAsync()
    {
        var item = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue(_db.NextVideoId().PadRight(11, 'x')[..11]), "https://youtu.be/x", _db.Clock.GetUtcNow());
        await _db.Repository.AddAsync(item, CancellationToken.None);
        return item;
    }

    private async Task WaitUntilProcessedAsync(int count)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (_processor.Processed.Count < count)
        {
            Assert.True(DateTime.UtcNow < deadline, $"Only {_processor.Processed.Count} of {count} items were processed in time.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Moves the fake clock forward until the condition holds (the worker's timer fires only once it is waiting).</summary>
    private async Task AdvanceUntilProcessedAsync(int count, TimeSpan step)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (_processor.Processed.Count < count)
        {
            Assert.True(DateTime.UtcNow < deadline, "The worker never woke up.");
            _db.Clock.Advance(step);
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task A_submission_is_claimed_right_after_the_signal_with_no_polling_interval()
    {
        using var worker = Worker();
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken); // let it go idle with nothing due

        var item = await AddQueuedAsync();
        _signal.Raise();

        await WaitUntilProcessedAsync(1);
        Assert.Equal([item.Id], _processor.Processed);
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Without_a_signal_an_idle_worker_does_not_look_again()
    {
        using var worker = Worker();
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        await AddQueuedAsync(); // no Raise
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Empty(_processor.Processed);
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_signal_lost_before_startup_is_recovered_by_the_first_look_at_the_queue()
    {
        await AddQueuedAsync();
        using var worker = Worker();

        await worker.StartAsync(TestContext.Current.CancellationToken);

        await WaitUntilProcessedAsync(1);
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_idle_worker_sleeps_until_the_earliest_backoff_ends()
    {
        var item = await AddQueuedAsync();
        var claimed = await _db.Queue.ClaimNextAsync("other", TimeSpan.FromMinutes(15), CancellationToken.None);
        claimed!.ScheduleAutomaticRetry(_db.Clock.GetUtcNow().AddMinutes(10), _db.Clock.GetUtcNow());
        await _db.Repository.UpdateAsync(claimed, CancellationToken.None);
        using var worker = Worker();
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(150, TestContext.Current.CancellationToken);

        _db.Clock.Advance(TimeSpan.FromMinutes(5));
        await Task.Delay(150, TestContext.Current.CancellationToken);
        Assert.Empty(_processor.Processed);

        await AdvanceUntilProcessedAsync(1, TimeSpan.FromMinutes(1));
        Assert.Equal([item.Id], _processor.Processed);
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Between the look for work and the question how long to sleep, time goes on. What becomes due just then must not wait for a signal.</summary>
    [Theory]
    [InlineData("a submission")]
    [InlineData("a whole gist")]
    [InlineData("a lease")]
    public async Task What_becomes_due_while_the_worker_looks_is_not_missed(string what)
    {
        var ct = TestContext.Current.CancellationToken;
        var now = _db.Clock.GetUtcNow();
        var due = TimeSpan.FromSeconds(30);
        if (what == "a whole gist")
        {
            await AddFinishedAsync(i => i.RequestReprocessing(now));
            var claimed = (await _db.Queue.ClaimNextReprocessingAsync("other", TimeSpan.FromMinutes(15), ct))!;
            claimed.ReprocessLater(now + due, now);
            await _db.Repository.SaveReprocessingAsync(claimed, "other", ct);
        }
        else
        {
            await AddQueuedAsync();
            var claimed = (await _db.Queue.ClaimNextAsync("other", what == "a lease" ? due : TimeSpan.FromMinutes(15), ct))!;
            if (what == "a submission")
            {
                claimed.ScheduleAutomaticRetry(now + due, now);
                await _db.Repository.UpdateAsync(claimed, ct);
            }
        }

        using var worker = Worker(new FlakyQueue(_db.Queue, failures: 0, passes: () => _db.Clock.Advance(due)));
        await worker.StartAsync(ct);

        await WaitUntilProcessedAsync(1); // the clock stands still from here on, and nobody raises the signal
        await worker.StopAsync(ct);
    }

    [Fact]
    public async Task An_expired_lease_is_taken_over_when_it_runs_out()
    {
        var item = await AddQueuedAsync();
        await _db.Queue.ClaimNextAsync("crashed-worker", TimeSpan.FromMinutes(15), CancellationToken.None);
        using var worker = Worker();
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(150, TestContext.Current.CancellationToken);
        Assert.Empty(_processor.Processed);

        await AdvanceUntilProcessedAsync(1, TimeSpan.FromMinutes(1));

        Assert.Equal([item.Id], _processor.Processed);
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Items_are_processed_oldest_first()
    {
        var first = await AddQueuedAsync();
        var second = await AddQueuedAsync();
        using var worker = Worker();

        await worker.StartAsync(TestContext.Current.CancellationToken);

        await WaitUntilProcessedAsync(2);
        Assert.Equal([first.Id, second.Id], _processor.Processed);
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Item> AddFinishedAsync(Action<Item> asked)
    {
        var item = await AddQueuedAsync();
        var now = _db.Clock.GetUtcNow();
        item.Claim("w", now, now);
        item.BeginSummarising(now);
        item.Complete(now);
        await _db.Repository.UpdateAsync(item, TestContext.Current.CancellationToken);
        asked(item);
        await (item.ReprocessState == ReprocessState.Pending
            ? _db.Repository.RequestReprocessingAsync(item, TestContext.Current.CancellationToken)
            : _db.Repository.UpdateAsync(item, TestContext.Current.CancellationToken));
        return item;
    }

    [Fact]
    public async Task Suggestions_go_first_then_submissions_and_whole_gists_last()
    {
        var whole = await AddFinishedAsync(i => i.RequestReprocessing(_db.Clock.GetUtcNow()));
        var submitted = await AddQueuedAsync();
        var suggestion = await AddFinishedAsync(i => i.RequestSuggestion(_db.Clock.GetUtcNow()));
        using var worker = Worker();

        await worker.StartAsync(TestContext.Current.CancellationToken);

        await WaitUntilProcessedAsync(3);
        Assert.Equal(["again " + suggestion.Id, submitted.Id, "whole " + whole.Id], _processor.Processed);
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_database_error_is_survived_and_retried_after_a_pause()
    {
        await AddQueuedAsync();
        using var worker = Worker(new FlakyQueue(_db.Queue, failures: 1));
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(150, TestContext.Current.CancellationToken);
        Assert.Empty(_processor.Processed);

        await AdvanceUntilProcessedAsync(1, ProcessingWorker.ErrorBackoff);

        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Stopping_during_the_error_pause_ends_the_worker()
    {
        using var worker = Worker(new FlakyQueue(_db.Queue, failures: 100));
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(150, TestContext.Current.CancellationToken);

        await worker.StopAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }
}
