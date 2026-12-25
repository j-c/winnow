using Winnow.Core.Abstractions;
using Winnow.Core.Taste;
using Winnow.Infrastructure.Processing;

namespace Winnow.Web.Api;

/// <summary>What there is to show about checks of the owner's taste (003 US5).</summary>
/// <param name="Plan">What a check would do now.</param>
/// <param name="Unfinished">The last check, when it was stopped or interrupted.</param>
public sealed record TasteCheckView(CheckPlan Plan, TasteCheck? Running, TasteCheck? Unfinished, FinishedCheck? Latest);

/// <param name="TasteChangedSince">The owner's description is another one now than the one that was checked.</param>
public sealed record FinishedCheck(TasteCheck Check, CheckSummary Summary, IReadOnlyList<RatedDifference> Differences, bool TasteChangedSince);

/// <summary>A gist where the current taste differs from the owner.</summary>
public sealed record RatedDifference(CheckResult Result, RatedItem Rated);

public sealed class CheckViewLoader(
    ITasteCheckRepository checks, ITasteRepository taste, TasteDescriptionService description, CheckPlanner planner, TasteCheckRunner runner)
{
    public async Task<TasteCheckView> LoadAsync(CancellationToken cancellationToken)
    {
        var (stored, running) = await ReadAsync(cancellationToken);
        return new TasteCheckView(
            await planner.PlanAsync(cancellationToken),
            running,
            stored.FirstOrDefault(c => c.State != TasteCheckState.Finished && c != running),
            stored.FirstOrDefault(c => c.State == TasteCheckState.Finished) is { } finished ? await LoadFinishedAsync(finished, cancellationToken) : null);
    }

    public async Task<TasteCheck?> LoadRunningAsync(CancellationToken cancellationToken) => (await ReadAsync(cancellationToken)).Running;

    private async Task<(IReadOnlyList<TasteCheck> Stored, TasteCheck? Running)> ReadAsync(CancellationToken ct)
    {
        // Read this first: a check that ends in between is then shown as running once more, and the event of its end comes after.
        var runningId = runner.RunningId;
        var stored = await checks.ListAsync(ct);
        return (stored, stored.FirstOrDefault(c => c.Id == runningId && c.State == TasteCheckState.Running));
    }

    /// <summary>Null when all ratings that it judged have been removed.</summary>
    private async Task<FinishedCheck?> LoadFinishedAsync(TasteCheck check, CancellationToken ct)
    {
        var results = await checks.GetResultsAsync(check.Id, ct);
        if (results.Count == 0)
        {
            return null;
        }

        var summary = CheckSummary.Of(results);
        var rated = (await taste.ListRatedAsync([.. summary.Differences.Select(d => d.RatingId)], ct)).ToDictionary(r => r.Rating.Id);
        return new FinishedCheck(
            check,
            summary,
            [.. summary.Differences.Where(d => rated.ContainsKey(d.RatingId)).Select(d => new RatedDifference(d, rated[d.RatingId]))],
            (await description.GetAsync(ct)).Hash != check.TasteHash);
    }
}
