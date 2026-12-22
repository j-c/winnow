namespace Winnow.Core.Gists;

/// <summary>
/// Roughly how the time of a source divides (003 research R2): carried by the key points, substance beyond the gist, and filler, each
/// rounded to 5%. A list of parts does not show how much time they take; their starts do, because each part lasts until the next begins.
/// </summary>
public sealed record TimeShares(int KeyPoints, int Substance, int Filler)
{
    /// <returns>Null when the length is unknown or the gist has no additions to divide the time with.</returns>
    public static TimeShares? Of(Gist gist, int? durationSeconds)
    {
        if (gist.Additions is not { } additions || durationSeconds is not { } duration)
        {
            return null;
        }

        var parts = gist.KeyPoints.Select(k => (Start: k.StartSeconds, Kind: (AdditionKind?)null))
            .Concat(additions.Select(a => (Start: a.StartSeconds, Kind: (AdditionKind?)a.Kind)))
            .OrderBy(p => p.Start)
            .ToList();
        double carried = 0, substance = 0, filler = 0;
        for (var i = 0; i < parts.Count; i++)
        {
            var end = i + 1 < parts.Count ? parts[i + 1].Start : duration;
            var seconds = Covered(parts[i].Start, end, gist.UncoveredRanges);
            switch (parts[i].Kind)
            {
                case AdditionKind.Substance:
                    substance += seconds;
                    break;
                case AdditionKind.Filler:
                    filler += seconds;
                    break;
                default:
                    carried += seconds;
                    break;
            }
        }

        var total = carried + substance + filler;
        return total <= 0 ? null : new TimeShares(Round(carried / total), Round(substance / total), Round(filler / total));
    }

    /// <summary>The seconds between two starts, without the ranges the gist does not cover.</summary>
    private static int Covered(int start, int end, IReadOnlyList<TimeRange> uncovered) =>
        Math.Max(0, end - start - uncovered.Sum(r => Math.Max(0, Math.Min(end, r.EndSeconds) - Math.Max(start, r.StartSeconds))));

    private static int Round(double share) => (int)Math.Round(share * 20) * 5;
}
