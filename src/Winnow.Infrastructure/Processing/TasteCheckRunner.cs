using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Llm;
using Winnow.Core.Taste;

namespace Winnow.Infrastructure.Processing;

public enum CheckStart
{
    Started,
    AlreadyRunning,
    NothingRated,
}

/// <summary>
/// Runs checks of the owner's taste (003 FR-030 to FR-033) beside the item workers, so that a check never holds up a submission. One at a
/// time, and with one model call at a time, because providers refuse too many at once (research R11).
/// </summary>
public sealed class TasteCheckRunner(
    ITasteCheckRepository checks,
    ITasteRepository taste,
    TasteDescriptionService description,
    SuggestionService suggestions,
    ILlmTaskCatalog tasks,
    IItemEvents events,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<TasteCheckRunner> logger) : BackgroundService
{
    private readonly Channel<Run> _runs = Channel.CreateBounded<Run>(1);
    private readonly SemaphoreSlim _starting = new(1, 1);
    private volatile Run? _current;

    /// <summary>The check that is running now, if any.</summary>
    public string? RunningId => _current?.Id;

    public async Task<CheckStart> TryStartAsync(CancellationToken cancellationToken)
    {
        await _starting.WaitAsync(cancellationToken);
        try
        {
            if (_current is not null)
            {
                return CheckStart.AlreadyRunning;
            }

            // What there is now is what is checked. A rating that comes later is for the next check.
            var rated = await taste.ListRatedAsync(null, cancellationToken);
            if (rated.Count == 0)
            {
                return CheckStart.NothingRated;
            }

            var current = await description.GetAsync(cancellationToken);
            var task = tasks.Get(VerdictMaker.TaskName);
            var check = TasteCheck.Start(ids.NewId(), rated.Count, task.Provider, task.Model, current.Hash, time.GetUtcNow());
            await checks.AddAsync(check, CancellationToken.None);
            var run = new Run(check.Id, [.. rated.OrderByDescending(r => r.Rating.RatedAt)], current);
            _current = run;
            events.Publish(new ItemChange(run.Id, ItemChangeKind.CheckProgress));
            _runs.Writer.TryWrite(run);
            return CheckStart.Started;
        }
        finally
        {
            _starting.Release();
        }
    }

    /// <summary>Stops the running check, if there is one, and waits until it has ended.</summary>
    public async Task StopCheckAsync(CancellationToken cancellationToken)
    {
        if (_current is { } run)
        {
            await run.Stop.CancelAsync();
            await run.Ended.Task.WaitAsync(cancellationToken);
        }
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await checks.InterruptRunningAsync(time.GetUtcNow(), cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var run in _runs.Reader.ReadAllAsync(stoppingToken))
            {
                await RunAsync(run, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    private async Task RunAsync(Run run, CancellationToken stoppingToken)
    {
        var end = TasteCheckState.Interrupted;
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(run.Stop.Token, stoppingToken);
            end = await JudgeAllAsync(run, stop.Token) ? TasteCheckState.Finished : TasteCheckState.Stopped;
        }
        catch (OperationCanceledException)
        {
            end = stoppingToken.IsCancellationRequested ? TasteCheckState.Interrupted : TasteCheckState.Stopped;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Check {CheckId} was interrupted by an error", run.Id);
        }

        try
        {
            await checks.EndAsync(run.Id, end, time.GetUtcNow(), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The end of check {CheckId} could not be stored", run.Id);
        }

        logger.LogInformation("Check {CheckId} ended: {State}", run.Id, end);
        _current = null;
        run.Ended.SetResult();
        events.Publish(new ItemChange(run.Id, ItemChangeKind.CheckProgress));
    }

    /// <returns>False when the check was deleted meanwhile, because the owner had all ratings forgotten.</returns>
    private async Task<bool> JudgeAllAsync(Run run, CancellationToken ct)
    {
        foreach (var rated in run.Rated)
        {
            // Ratings that were removed since the start are neither judged nor learned from.
            var there = (await taste.ListRatingIdsAsync(ct)).ToHashSet();
            CheckResult? result = null;
            if (there.Contains(rated.Rating.Id))
            {
                var judgement = await JudgeAsync(rated, run.Rated.Where(r => there.Contains(r.Rating.Id)), run, ct);
                result = CheckResult.Of(run.Id, rated, judgement);
            }

            if (!await checks.AddResultAsync(run.Id, result, ct))
            {
                return false;
            }

            events.Publish(new ItemChange(run.Id, ItemChangeKind.CheckProgress));
        }

        return true;
    }

    /// <summary>One gist that cannot be judged does not end the check: it is counted as failed.</summary>
    private async Task<Judgement?> JudgeAsync(RatedItem rated, IEnumerable<RatedItem> ratings, Run run, CancellationToken ct)
    {
        try
        {
            return await suggestions.JudgeTwiceAsync(rated, ratings, run.Taste, run.Id, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Check {CheckId} could not judge item {ItemId}", run.Id, rated.Item.Id);
            return null;
        }
    }

    private sealed record Run(string Id, IReadOnlyList<RatedItem> Rated, CurrentTaste Taste)
    {
        public CancellationTokenSource Stop { get; } = new();

        public TaskCompletionSource Ended { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
