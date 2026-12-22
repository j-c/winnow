using Winnow.Core.Gists;

namespace Winnow.Core.Taste;

public enum TasteCheckState
{
    Running,
    Finished,

    /// <summary>The owner stopped it.</summary>
    Stopped,

    /// <summary>The app stopped, or something went wrong, before it was through.</summary>
    Interrupted,
}

/// <summary>
/// One run over everything the owner has rated: each gist is judged with the default taste and with the owner's, to see which agrees with
/// them more often (003 FR-030 to FR-033).
/// </summary>
public sealed class TasteCheck
{
    private TasteCheck()
    {
    }

    public string Id { get; private set; } = null!;

    public TasteCheckState State { get; private set; }

    /// <summary>How many rated gists it judges, and how many of them it is through with.</summary>
    public int Total { get; private set; }

    public int Done { get; private set; }

    public string Provider { get; private set; } = null!;

    public string Model { get; private set; } = null!;

    /// <summary>The description that was checked, as <see cref="TasteText.HashOf"/>.</summary>
    public string TasteHash { get; private set; } = null!;

    /// <summary>What all its model calls took, those for missing lists included.</summary>
    public int InputTokens { get; private set; }

    public int OutputTokens { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public static TasteCheck Start(string id, int total, string provider, string model, string tasteHash, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(total, 1);
        return new TasteCheck
        {
            Id = id,
            State = TasteCheckState.Running,
            Total = total,
            Provider = provider,
            Model = model,
            TasteHash = tasteHash,
            StartedAt = now,
        };
    }

    public void End(TasteCheckState state, int inputTokens, int outputTokens, DateTimeOffset now)
    {
        if (State != TasteCheckState.Running || state == TasteCheckState.Running)
        {
            throw new InvalidOperationException($"A check cannot go from {State} to {state}.");
        }

        State = state;
        InputTokens = inputTokens;
        OutputTokens = outputTokens;
        EndedAt = now;
    }
}

/// <summary>What came out for one rating. It is deleted together with the rating.</summary>
public sealed class CheckResult
{
    private CheckResult()
    {
    }

    public string CheckId { get; private set; } = null!;

    public string RatingId { get; private set; } = null!;

    /// <summary>What the owner had said when the check ran, and whether the item was marked as watched then.</summary>
    public Verdict OwnersVerdict { get; private set; }

    public bool Watched { get; private set; }

    /// <summary>With the default description and no ratings. Null, like <see cref="CurrentVerdict"/>, when the item could not be judged.</summary>
    public Verdict? DefaultVerdict { get; private set; }

    public bool DefaultCloseCall { get; private set; }

    /// <summary>With the owner's description and their other ratings.</summary>
    public Verdict? CurrentVerdict { get; private set; }

    public bool CurrentCloseCall { get; private set; }

    public bool Failed => DefaultVerdict is null || CurrentVerdict is null;

    /// <param name="judgement">Null when the item could not be judged; then it counts for neither side.</param>
    public static CheckResult Of(string checkId, RatedItem rated, Judgement? judgement) => new()
    {
        CheckId = checkId,
        RatingId = rated.Rating.Id,
        OwnersVerdict = rated.Rating.Verdict,
        Watched = rated.Item.WatchedAt is not null,
        DefaultVerdict = judgement?.Default.Verdict,
        DefaultCloseCall = judgement?.Default.CloseCall ?? false,
        CurrentVerdict = judgement?.Current.Verdict,
        CurrentCloseCall = judgement?.Current.CloseCall ?? false,
    };
}

/// <summary>One gist judged twice, without storing either verdict.</summary>
public sealed record Judgement(VerdictDraft Default, VerdictDraft Current);

/// <summary>On how many of how many gists a verdict is the same as the owner's.</summary>
public sealed record Agreement(int Agreed, int Of);

/// <param name="ByVerdict">For the gists that the owner gave each verdict.</param>
/// <param name="Watched">For those marked as watched, whose rating is the most reliable.</param>
public sealed record AgreementWithOwner(Agreement Total, IReadOnlyDictionary<Verdict, Agreement> ByVerdict, Agreement Watched);

/// <summary>The counts of a check (003 FR-032).</summary>
/// <param name="Failed">Gists that could not be judged. They are in no other count.</param>
/// <param name="WrongSkips">Skips of the current taste that the owner disagrees with, and how many of them were marked as close calls.</param>
/// <param name="Differences">Where the current taste differs from the owner.</param>
public sealed record CheckSummary(
    AgreementWithOwner Default,
    AgreementWithOwner Current,
    int Failed,
    int WrongSkips,
    int WrongSkipsMarkedClose,
    IReadOnlyList<CheckResult> Differences)
{
    /// <summary>With fewer judged gists than this, the counts say nothing.</summary>
    public const int EnoughRatings = 10;

    public bool TooFew => Current.Total.Of < EnoughRatings;

    public static CheckSummary Of(IReadOnlyList<CheckResult> results)
    {
        var judged = results.Where(r => !r.Failed).ToList();
        var wrongSkips = judged.Where(r => r.CurrentVerdict == Verdict.Skip && r.OwnersVerdict != Verdict.Skip).ToList();
        return new CheckSummary(
            Count(judged, r => r.DefaultVerdict),
            Count(judged, r => r.CurrentVerdict),
            results.Count - judged.Count,
            wrongSkips.Count,
            wrongSkips.Count(r => r.CurrentCloseCall),
            [.. judged.Where(r => r.CurrentVerdict != r.OwnersVerdict)]);
    }

    private static AgreementWithOwner Count(IReadOnlyList<CheckResult> judged, Func<CheckResult, Verdict?> verdict)
    {
        return new AgreementWithOwner(
            Agree(judged),
            Enum.GetValues<Verdict>().ToDictionary(v => v, v => Agree(judged.Where(r => r.OwnersVerdict == v))),
            Agree(judged.Where(r => r.Watched)));

        Agreement Agree(IEnumerable<CheckResult> of)
        {
            var counted = of.ToList();
            return new Agreement(counted.Count(r => verdict(r) == r.OwnersVerdict), counted.Count);
        }
    }
}
