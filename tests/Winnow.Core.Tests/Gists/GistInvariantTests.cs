using Winnow.Core.Gists;
using Winnow.Core.Items;

namespace Winnow.Core.Tests.Gists;

public class GistInvariantTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);

    private static KeyPointDraft Draft(int start, bool jump = false, string? quote = null) => new($"Point at {start}", start, quote, jump);

    private static List<KeyPointDraft> Points(params int[] starts) => starts.Select(s => Draft(s)).ToList();

    private static Gist Make(
        IReadOnlyList<KeyPointDraft>? points = null,
        Verdict verdict = Verdict.Watch,
        IReadOnlyList<TimeRange>? uncovered = null,
        int duration = 600,
        string tldr = "A short summary.",
        string reason = "Worth the time.",
        string audience = "Beginners.",
        string language = "en") =>
        Gist.Create("01JD0000000000000000000001", language, tldr, verdict, reason, audience, points ?? Points(10, 100, 300), uncovered ?? [], "main", "model-x", Now, duration);

    [Fact]
    public void Creates_a_full_gist_with_ordered_key_points()
    {
        var gist = Make(Points(300, 10, 100));

        Assert.Equal("01JD0000000000000000000001", gist.ItemId);
        Assert.Equal("en", gist.Language);
        Assert.Equal("A short summary.", gist.Tldr);
        Assert.Equal(Verdict.Watch, gist.Verdict);
        Assert.Equal("Worth the time.", gist.VerdictReason);
        Assert.Equal("Beginners.", gist.Audience);
        Assert.Equal(Completeness.Full, gist.Completeness);
        Assert.Empty(gist.UncoveredRanges);
        Assert.Equal("main", gist.Provider);
        Assert.Equal("model-x", gist.Model);
        Assert.Equal(Now, gist.CreatedAt);
        Assert.Equal([10, 100, 300], gist.KeyPoints.Select(k => k.StartSeconds));
        Assert.Equal([1, 2, 3], gist.KeyPoints.Select(k => k.Ordinal));
        Assert.All(gist.KeyPoints, k => Assert.Equal(gist.ItemId, k.GistItemId));
    }

    [Fact]
    public void Equal_start_times_keep_their_given_order()
    {
        var gist = Make([new("first", 50, null, false), new("second", 50, null, false), Draft(5)]);

        Assert.Equal(["Point at 5", "first", "second"], gist.KeyPoints.Select(k => k.Text));
    }

    [Theory]
    [InlineData(2, 600)]
    [InlineData(0, 600)]
    [InlineData(13, 600)]
    [InlineData(0, 100)]
    [InlineData(13, 100)]
    public void Rejects_key_point_counts_outside_the_allowed_range(int count, int duration)
    {
        var points = Enumerable.Range(0, count).Select(i => Draft(i)).ToList();

        Assert.Throws<ArgumentException>(() => Make(points, duration: duration));
    }

    [Theory]
    [InlineData(3, 600)]
    [InlineData(12, 600)]
    [InlineData(1, 179)]
    [InlineData(2, 179)]
    [InlineData(1, 19)]
    public void Accepts_key_point_counts_in_range(int count, int duration)
    {
        var points = Enumerable.Range(0, count).Select(i => Draft(i)).ToList();

        Assert.Equal(count, Make(points, duration: duration).KeyPoints.Count);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(600)]
    [InlineData(601)]
    public void Rejects_key_points_outside_the_video(int start)
    {
        Assert.Throws<ArgumentException>(() => Make(Points(10, 100, start)));
    }

    [Fact]
    public void Skim_requires_at_least_one_key_point_worth_jumping_to()
    {
        Assert.Throws<ArgumentException>(() => Make(Points(10, 100, 300), Verdict.Skim));

        var gist = Make([Draft(10), Draft(100, jump: true), Draft(300)], Verdict.Skim);

        Assert.Equal([false, true, false], gist.KeyPoints.Select(k => k.WorthJumpingTo));
    }

    [Theory]
    [InlineData(Verdict.Watch)]
    [InlineData(Verdict.Skip)]
    public void Only_a_skim_verdict_may_flag_key_points(Verdict verdict)
    {
        Assert.Throws<ArgumentException>(() => Make([Draft(10), Draft(100, jump: true), Draft(300)], verdict));
    }

    [Fact]
    public void Uncovered_ranges_make_the_gist_partial_and_are_kept_in_order()
    {
        var gist = Make(uncovered: [new TimeRange(300, 360), new TimeRange(60, 120)]);

        Assert.Equal(Completeness.Partial, gist.Completeness);
        Assert.Equal([new TimeRange(60, 120), new TimeRange(300, 360)], gist.UncoveredRanges);
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(10, 5)]
    [InlineData(-1, 5)]
    public void Rejects_invalid_ranges(int start, int end)
    {
        Assert.Throws<ArgumentException>(() => Make(uncovered: [new TimeRange(start, end)]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Rejects_blank_text_fields(string blank)
    {
        Assert.Throws<ArgumentException>(() => Make(tldr: blank));
        Assert.Throws<ArgumentException>(() => Make(reason: blank));
        Assert.Throws<ArgumentException>(() => Make(audience: blank));
        Assert.Throws<ArgumentException>(() => Make(language: blank));
        Assert.Throws<ArgumentException>(() => Make([new(blank, 10, null, false), Draft(20), Draft(30)]));
    }

    [Fact]
    public void A_blank_quote_is_treated_as_no_quote()
    {
        var gist = Make([new("a", 10, "  ", false), new("b", 20, "verbatim words", false), Draft(30)]);

        Assert.Null(gist.KeyPoints[0].Quote);
        Assert.Equal("verbatim words", gist.KeyPoints[1].Quote);
    }

    [Fact]
    public void Key_points_expose_the_video_link_and_transcript_anchor()
    {
        var gist = Make(Points(125, 200, 300));
        var point = gist.KeyPoints[0];

        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=125s", point.VideoUrl(YouTubeVideoId.FromValue("dQw4w9WgXcQ")));
        Assert.Equal("t125", point.TranscriptAnchor);
    }

    [Fact]
    public void Time_ranges_know_their_length_and_validate_themselves()
    {
        Assert.Equal(60, new TimeRange(60, 120).LengthSeconds);
        Assert.Throws<ArgumentException>(() => TimeRange.Validate(new TimeRange(5, 5)));
    }
}
