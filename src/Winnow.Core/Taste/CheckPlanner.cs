using Winnow.Core.Abstractions;
using Winnow.Core.Gists;

namespace Winnow.Core.Taste;

/// <summary>What a check would do now (003 FR-031).</summary>
/// <param name="MissingAdditions">Gists that have no list of what watching adds yet: it is written first, and kept.</param>
/// <param name="ModelCalls">As long as none has to be repeated.</param>
public sealed record CheckPlan(int Gists, int MissingAdditions, int ModelCalls);

public sealed class CheckPlanner(IItemRepository items, ITasteRepository taste, AdditionsWriter writer)
{
    /// <summary>One verdict with the default taste, one with the owner's.</summary>
    private const int VerdictsPerGist = 2;

    public async Task<CheckPlan> PlanAsync(CancellationToken cancellationToken)
    {
        var rated = await taste.ListRatedAsync(null, cancellationToken);
        var missing = rated.Where(r => r.Gist.Additions is null).ToList();
        var calls = rated.Count * VerdictsPerGist;
        foreach (var item in missing)
        {
            if (await items.GetTranscriptAsync(item.Item.Id, cancellationToken) is { } transcript)
            {
                calls += writer.CountCalls(item.Gist, transcript);
            }
        }

        return new CheckPlan(rated.Count, missing.Count, calls);
    }
}
