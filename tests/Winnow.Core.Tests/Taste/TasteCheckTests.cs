using Winnow.Core.Gists;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Taste;

/// <summary>What a check counts (003 FR-032).</summary>
public class TasteCheckTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 5, 9, 30, 0, TimeSpan.Zero);

    private static CheckResult Result(string id, Verdict owner, Verdict? byDefault, Verdict? current, bool close = false, bool watched = false) => CheckResult.Of(
        "check", RatedItems.Rated(id, owner, watched: watched),
        byDefault is { } d && current is { } c ? new Judgement(new VerdictDraft(d, "r", false, [], "p", "m"), new VerdictDraft(c, "r", close, [], "p", "m")) : null);

    [Fact]
    public void Both_tastes_are_counted_in_total_for_each_verdict_and_for_what_was_watched()
    {
        var summary = CheckSummary.Of(
        [
            Result("a", Verdict.Watch, Verdict.Watch, Verdict.Watch, watched: true),
            Result("b", Verdict.Watch, Verdict.Skip, Verdict.Watch, watched: true),
            Result("c", Verdict.Watch, Verdict.Skip, Verdict.Skim),
            Result("d", Verdict.Skip, Verdict.Watch, Verdict.Skip),
        ]);

        Assert.Equal((new Agreement(1, 4), new Agreement(3, 4)), (summary.Default.Total, summary.Current.Total));
        Assert.Equal((new Agreement(1, 3), new Agreement(2, 3)), (summary.Default.ByVerdict[Verdict.Watch], summary.Current.ByVerdict[Verdict.Watch]));
        Assert.Equal((new Agreement(0, 1), new Agreement(1, 1)), (summary.Default.ByVerdict[Verdict.Skip], summary.Current.ByVerdict[Verdict.Skip]));
        Assert.Equal(new Agreement(0, 0), summary.Current.ByVerdict[Verdict.Skim]);
        Assert.Equal((new Agreement(1, 2), new Agreement(2, 2)), (summary.Default.Watched, summary.Current.Watched));
        Assert.Equal("r-c", Assert.Single(summary.Differences).RatingId);
        Assert.Equal((0, 0, 0), (summary.Failed, summary.WrongSkips, summary.WrongSkipsMarkedClose));
    }

    [Fact]
    public void Wrong_skips_of_the_owners_taste_are_counted_with_how_many_were_close_calls()
    {
        var summary = CheckSummary.Of(
        [
            Result("a", Verdict.Watch, Verdict.Watch, Verdict.Skip, close: true),
            Result("b", Verdict.Skim, Verdict.Watch, Verdict.Skip),
            Result("c", Verdict.Skip, Verdict.Watch, Verdict.Skip, close: true),
            Result("d", Verdict.Watch, Verdict.Skip, Verdict.Watch),
        ]);

        Assert.Equal((2, 1), (summary.WrongSkips, summary.WrongSkipsMarkedClose));
        Assert.Equal(["r-a", "r-b"], summary.Differences.Select(d => d.RatingId));
    }

    [Theory]
    [InlineData(null, Verdict.Watch)]
    [InlineData(Verdict.Watch, null)]
    public void A_gist_that_could_not_be_judged_is_in_neither_count(Verdict? byDefault, Verdict? current)
    {
        var summary = CheckSummary.Of([Result("a", Verdict.Watch, byDefault, current, watched: true), Result("b", Verdict.Skip, Verdict.Skip, Verdict.Skip)]);

        Assert.Equal((1, new Agreement(1, 1), new Agreement(1, 1), new Agreement(0, 0)), (summary.Failed, summary.Default.Total, summary.Current.Total, summary.Current.Watched));
        Assert.Empty(summary.Differences);
    }

    [Theory]
    [InlineData(9, 0, true)]
    [InlineData(9, 1, true)]
    [InlineData(10, 0, false)]
    public void Under_ten_judged_gists_are_too_few(int judged, int failed, bool tooFew)
    {
        var results = Enumerable.Range(0, judged).Select(i => Result($"j{i}", Verdict.Skip, Verdict.Skip, Verdict.Skip))
            .Concat(Enumerable.Range(0, failed).Select(i => Result($"f{i}", Verdict.Skip, null, null)));

        Assert.Equal(tooFew, CheckSummary.Of([.. results]).TooFew);
    }

    [Fact]
    public void A_check_ends_once_with_its_tokens()
    {
        var check = TasteCheck.Start("id", 12, "main", "model", "hash", Now);
        Assert.Equal((TasteCheckState.Running, 12, 0, null), (check.State, check.Total, check.Done, check.EndedAt));

        check.End(TasteCheckState.Stopped, 5, 6, Now.AddMinutes(1));

        Assert.Equal((TasteCheckState.Stopped, 5, 6, Now.AddMinutes(1)), (check.State, check.InputTokens, check.OutputTokens, check.EndedAt));
        Assert.Throws<InvalidOperationException>(() => check.End(TasteCheckState.Finished, 0, 0, Now));
        Assert.Throws<InvalidOperationException>(() => TasteCheck.Start("id", 1, "main", "model", "hash", Now).End(TasteCheckState.Running, 0, 0, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => TasteCheck.Start("id", 0, "main", "model", "hash", Now));
    }
}
