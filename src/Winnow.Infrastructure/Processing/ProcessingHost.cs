using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.Processing;

/// <summary>
/// Starts <c>Winnow:Workers</c> workers that share one signal. First it puts items a previous run left in progress back
/// in the queue, so a restart resumes them (FR-009a); the workers start only after that.
/// </summary>
public sealed class ProcessingHost(
    IItemQueue queue,
    IItemProcessor processor,
    IProcessingSignal signal,
    IItemEvents events,
    WinnowOptions options,
    TimeProvider time,
    ILoggerFactory loggerFactory,
    ProcessingCancellationRegistry? cancellations = null) : IHostedService
{
    private readonly List<ProcessingWorker> _workers = [];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger<ProcessingHost>();
        var recovered = await queue.RecoverInterruptedAsync(cancellationToken);
        foreach (var id in recovered)
        {
            events.Publish(new ItemChange(id, ItemChangeKind.Updated));
        }

        if (recovered.Count > 0)
        {
            logger.LogInformation("Re-queued {Count} item(s) left in progress by the previous run", recovered.Count);
        }

        for (var n = 1; n <= options.Workers; n++)
        {
            var worker = new ProcessingWorker(
                $"{Environment.MachineName}-{n}", queue, processor, signal, options, time, loggerFactory.CreateLogger<ProcessingWorker>(), cancellations);
            _workers.Add(worker);
            await worker.StartAsync(cancellationToken);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var worker in _workers)
        {
            await worker.StopAsync(cancellationToken);
        }
    }
}
