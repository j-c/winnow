using Winnow.Core.Gists;

namespace Winnow.Core.Tests.Gists;

public class TimeSharesTests
{
    private static Gist Make(IReadOnlyList<Addition>? additions, IReadOnlyList<TimeRange>? uncovered = null, params int[] points) =>
        Gist.Create("item", "en", "tldr", "who", [.. points.Select(p => new KeyPointDraft("point", p, null))], uncovered ?? [], additions, "p", "m", DateTimeOffset.UnixEpoch, 1000);

    [Fact]
    public void Each_part_lasts_until_the_next_one_starts_and_the_last_until_the_end()
    {
        // Filler 0-100, key point 100-400, substance 400-600, key points 600-1000.
        var gist = Make([new(0, "intro", AdditionKind.Filler), new(400, "example", AdditionKind.Substance)], null, 100, 600, 700);

        Assert.Equal(new TimeShares(70, 20, 10), TimeShares.Of(gist, 1000));
    }

    [Fact]
    public void The_time_before_the_first_part_belongs_to_nothing()
    {
        var gist = Make([new(750, "outro", AdditionKind.Filler)], null, 500, 600, 700);

        Assert.Equal(new TimeShares(50, 0, 50), TimeShares.Of(gist, 1000));
    }

    [Fact]
    public void Shares_are_rounded_to_five_percent()
    {
        var gist = Make([new(927, "outro", AdditionKind.Filler)], null, 0, 100, 200);

        Assert.Equal(new TimeShares(95, 0, 5), TimeShares.Of(gist, 1000));
    }

    [Fact]
    public void Ranges_the_gist_does_not_cover_do_not_count()
    {
        // 0-400 key points, 400-1000 filler of which 500-900 is missing: 400 against 200 seconds.
        var gist = Make([new(400, "aside", AdditionKind.Filler)], [new TimeRange(500, 900)], 0, 100, 200);

        Assert.Equal(new TimeShares(65, 0, 35), TimeShares.Of(gist, 1000));
    }

    [Fact]
    public void Nothing_can_be_said_without_a_length_or_additions_or_any_covered_time()
    {
        Assert.Null(TimeShares.Of(Make([], null, 0, 1, 2), null));
        Assert.Null(TimeShares.Of(Make(null, null, 0, 1, 2), 1000));
        Assert.Null(TimeShares.Of(Make([], [new TimeRange(0, 1000)], 0, 1, 2), 1000));
    }
}
