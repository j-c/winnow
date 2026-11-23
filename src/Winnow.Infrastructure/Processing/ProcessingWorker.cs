using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.Processing;

/// <summary>
/// Claims due items and processes them. Idle, it sleeps until a submission raises the signal or the earliest
/// backoff or lease expires, whichever is first: no fixed-interval polling (research R6).
/// </summary>
public sealed class ProcessingWorker(
    string workerId,
    IItemQueue queue,
    IItemProcessor processor,
    IProcessingSignal signal,
    WinnowOptions options,
    TimeProvider time,
    ILogger<ProcessingWorker> logger) : BackgroundService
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
                var item = await queue.ClaimNextAsync(workerId, lease, stoppingToken);
                if (item is not null)
                {
                    await processor.ProcessAsync(item, stoppingToken);
                    continue;
                }

                var nextDue = await queue.GetNextDueAtAsync(stoppingToken);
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

    private static TimeSpan TimeSpanMax(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
