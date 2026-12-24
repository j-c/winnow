using Winnow.Core.Gists;
using Winnow.Core.Items;

namespace Winnow.Core.Tests.Gists;

public class GistInvariantTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);

    private static KeyPointDraft Draft(int start) => new($"Point at {start}", start, null);

    private static List<KeyPointDraft> Points(params int[] starts) => starts.Select(s => Draft(s)).ToList();

    private static Gist Make(
        IReadOnlyList<KeyPointDraft>? points = null,
        IReadOnlyList<TimeRange>? uncovered = null,
        int duration = 600,
        string tldr = "A short summary.",
        string audience = "Beginners.",
        string language = "en",
        IReadOnlyList<Addition>? additions = null) =>
        Gist.Create("01JD0000000000000000000001", language, tldr, audience, points ?? Points(10, 100, 300), uncovered ?? [], additions, "main", "model-x", Now, duration);

    [Fact]
    public void Creates_a_full_gist_with_ordered_key_points()
    {
        var gist = Make(Points(300, 10, 100));

        Assert.Equal("01JD0000000000000000000001", gist.ItemId);
        Assert.Equal("en", gist.Language);
        Assert.Equal("A short summary.", gist.Tldr);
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
        var gist = Make([new("first", 50, null), new("second", 50, null), Draft(5)]);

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
        Assert.Throws<ArgumentException>(() => Make(audience: blank));
        Assert.Throws<ArgumentException>(() => Make(language: blank));
        Assert.Throws<ArgumentException>(() => Make([new(blank, 10, null), Draft(20), Draft(30)]));
    }

    [Fact]
    public void A_blank_quote_is_treated_as_no_quote()
    {
        var gist = Make([new("a", 10, "  "), new("b", 20, "verbatim words"), Draft(30)]);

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

    [Fact]
    public void Additions_never_made_none_and_some_are_three_different_things()
    {
        Assert.Null(Make().Additions);
        Assert.Empty(Make(additions: [])!.Additions!);

        var gist = Make(additions: [new(300, "later", AdditionKind.Substance), new(20, "earlier", AdditionKind.Filler)]);

        Assert.Equal([20, 300], gist.Additions!.Select(a => a.StartSeconds));
    }

    [Fact]
    public void An_older_gist_can_get_its_additions_once_and_nothing_else_changes()
    {
        var gist = Make();
        var points = gist.KeyPoints.ToList();

        gist.AddAdditions([new(50, "a worked example", AdditionKind.Substance)]);

        Assert.Equal("a worked example", Assert.Single(gist.Additions!).What);
        Assert.Equal(points, gist.KeyPoints);
        Assert.Equal(("A short summary.", "Beginners."), (gist.Tldr, gist.Audience));
        Assert.Throws<InvalidOperationException>(() => gist.AddAdditions([]));
        Assert.Throws<InvalidOperationException>(() => Make(additions: []).AddAdditions([]));
    }

    [Fact]
    public void Rejects_too_many_or_unusable_additions()
    {
        Assert.Equal(12, Make(additions: [.. Enumerable.Range(0, 12).Select(i => new Addition(i, "x", AdditionKind.Filler))]).Additions!.Count);
        Assert.Throws<ArgumentException>(() => Make(additions: [.. Enumerable.Range(0, 13).Select(i => new Addition(i, "x", AdditionKind.Filler))]));
        Assert.Throws<ArgumentException>(() => Make(additions: [new(-1, "x", AdditionKind.Filler)]));
        Assert.Throws<ArgumentException>(() => Make(additions: [new(1, " ", AdditionKind.Filler)]));
        Assert.Throws<ArgumentException>(() => Make(additions: [new(1, new string('x', 200), AdditionKind.Filler)]));
    }
}
