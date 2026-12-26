using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.Processing;

/// <summary>
/// Claims due items and processes them; first the suggestions somebody asked to have made again, and last the gists. Idle, it sleeps until a submission raises the signal or the earliest
/// backoff or lease expires, whichever is first: no fixed-interval polling (research R6).
/// </summary>
public sealed class ProcessingWorker(
    string workerId,
    IItemQueue queue,
    IItemProcessor processor,
    IProcessingSignal signal,
    WinnowOptions options,
    TimeProvider time,
    ILogger<ProcessingWorker> logger,
    ProcessingCancellationRegistry? cancellations = null) : BackgroundService
{
    /// <summary>How long to wait after an infrastructure error (e.g. the database is down) before trying again.</summary>
    internal static readonly TimeSpan ErrorBackoff = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        var lease = TimeSpan.FromMinutes(options.LeaseMinutes);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Read the version first: a signal raised while we look at the queue is then never missed.
                var seen = signal.Version;
                // The time too: what becomes due while we look is then not missed either.
                var began = time.GetUtcNow();
                if (await queue.ClaimNextSuggestionAsync(workerId, lease, stoppingToken) is { } finished)
                {
                    await WithHeartbeatAsync(finished, lease, processor.SuggestAgainAsync, stoppingToken);
                    continue;
                }

                var item = await queue.ClaimNextAsync(workerId, lease, stoppingToken);
                if (item is not null)
                {
                    await WithHeartbeatAsync(item, lease, processor.ProcessAsync, stoppingToken);
                    continue;
                }

                if (await queue.ClaimNextReprocessingAsync(workerId, lease, stoppingToken) is { } older)
                {
                    await WithHeartbeatAsync(older, lease, processor.ReprocessAsync, stoppingToken);
                    continue;
                }

                var nextDue = await queue.GetNextDueAtAsync(began, stoppingToken);
                TimeSpan? wait = nextDue is { } due ? TimeSpanMax(due - time.GetUtcNow(), TimeSpan.Zero) : null;
                await signal.WaitAsync(seen, wait, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Worker {WorkerId} hit an error; trying again shortly", workerId);
                try
                {
                    await Task.Delay(ErrorBackoff, time, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Runs the item while a heartbeat keeps its lease alive. If the lease is lost (the item was deleted or taken over)
    /// the processing is cancelled so its result is not written over someone else's.
    /// </summary>
    private async Task WithHeartbeatAsync(Item item, TimeSpan lease, Func<Item, CancellationToken, Task> work, CancellationToken stoppingToken)
    {
        using var processing = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var heartbeatStop = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var tracking = cancellations?.Track(item.Id, processing);
        var heartbeat = HeartbeatAsync(item, lease, processing, heartbeatStop.Token);
        try
        {
            await work(item, processing.Token);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning("Worker {WorkerId} stopped work on item {ItemId}: it was deleted or taken over", workerId, item.Id);
        }
        finally
        {
            await heartbeatStop.CancelAsync();
            await heartbeat;
        }
    }

    private async Task HeartbeatAsync(Item item, TimeSpan lease, CancellationTokenSource processing, CancellationToken stop)
    {
        try
        {
            using var timer = new PeriodicTimer(lease / 3, time);
            while (await timer.WaitForNextTickAsync(stop))
            {
                var expiresAt = time.GetUtcNow() + lease;
                if (!await queue.RenewLeaseAsync(item.Id, workerId, expiresAt, stop))
                {
                    await processing.CancelAsync();
                    return;
                }

                if (item.IsInProgress || item.IsMakingSuggestion || item.IsReprocessing)
                {
                    item.RenewLease(expiresAt);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Processing finished or the app is stopping.
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed renewal is not fatal; the lease only matters if the worker stalls for its whole length.
            logger.LogWarning(ex, "Worker {WorkerId} could not renew the lease on item {ItemId}", workerId, item.Id);
        }
    }

    private static TimeSpan TimeSpanMax(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
