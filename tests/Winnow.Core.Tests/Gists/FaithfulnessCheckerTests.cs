using Winnow.Core.Gists;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Tests.Gists;

public sealed class FaithfulnessCheckerTests
{
    // Segment starts: 0, 10, 20, ... 590 (60 segments, 10 minutes).
    private static readonly List<TranscriptSegment> Transcript =
    [
        .. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, i == 3 ? "So, the \"main\" idea: we ship it!" : $"Line number {i} of the talk.")),
    ];

    private static KeyPointDraft P(int start, string? quote = null, bool jump = false) => new($"Point at {start}", start, quote, jump);

    private static FaithfulnessResult Check(IReadOnlyList<KeyPointDraft> points, Verdict verdict = Verdict.Watch, int? duration = 600, int tolerance = 15) =>
        FaithfulnessChecker.Check(points, verdict, Transcript, duration, tolerance);

    [Fact]
    public void Valid_key_points_pass_through_unchanged()
    {
        var result = Check([P(0), P(100), P(300)]);

        Assert.Equal([0, 100, 300], result.KeyPoints.Select(k => k.StartSeconds));
        Assert.False(result.NeedsRetry);
        Assert.Empty(result.Notes);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(600)]
    [InlineData(5000)]
    public void Timestamps_outside_the_video_are_dropped(int outside)
    {
        var result = Check([P(0), P(100), P(300), P(outside)]);

        Assert.Equal(3, result.KeyPoints.Count);
        Assert.DoesNotContain(result.KeyPoints, k => k.StartSeconds == outside);
        Assert.Equal(1, result.DroppedKeyPoints);
        Assert.Single(result.Notes);
    }

    [Theory]
    [InlineData(104, 100)]
    [InlineData(96, 100)]
    [InlineData(106, 110)]
    [InlineData(115, 110)]
    [InlineData(124, 120)]
    public void A_timestamp_snaps_to_the_nearest_segment_start(int given, int expected)
    {
        var result = Check([P(0), P(given), P(300), P(400)]);

        Assert.Equal(expected, result.KeyPoints[1].StartSeconds);
    }

    [Fact]
    public void A_timestamp_exactly_between_two_segments_snaps_to_the_earlier_one()
    {
        var result = Check([P(0), P(105), P(300), P(400)]);

        Assert.Equal(100, result.KeyPoints[1].StartSeconds);
    }

    [Fact]
    public void A_timestamp_further_than_the_tolerance_from_any_segment_is_dropped()
    {
        var sparse = new List<TranscriptSegment> { new(0, 5, "start"), new(500, 5, "far away") };

        var result = FaithfulnessChecker.Check([P(0), P(200)], Verdict.Watch, sparse, 600, 15);

        Assert.Equal([0], result.KeyPoints.Select(k => k.StartSeconds));
        Assert.Equal(1, result.DroppedKeyPoints);
    }

    [Fact]
    public void A_snap_must_not_land_outside_the_video()
    {
        var result = FaithfulnessChecker.Check([P(0), P(95)], Verdict.Watch, [new(0, 5, "a"), new(100, 5, "b")], 100, 15);

        Assert.Equal([0], result.KeyPoints.Select(k => k.StartSeconds));
    }

    [Fact]
    public void Verbatim_quotes_are_kept_ignoring_case_whitespace_and_punctuation()
    {
        var result = Check([P(0), P(30, quote: "the MAIN idea   we ship it"), P(300)]);

        Assert.Equal("the MAIN idea   we ship it", result.KeyPoints[1].Quote);
        Assert.Equal(0, result.RemovedQuotes);
    }

    [Fact]
    public void A_quote_that_spans_segments_is_accepted()
    {
        var result = Check([P(0), P(40, quote: "ship it! Line number 4"), P(300)]);

        Assert.NotNull(result.KeyPoints[1].Quote);
    }

    [Fact]
    public void A_quote_that_is_not_in_the_captions_is_removed_but_the_key_point_stays()
    {
        var result = Check([P(0), P(30, quote: "we definitely did not say this"), P(300)]);

        Assert.Equal(3, result.KeyPoints.Count);
        Assert.Null(result.KeyPoints[1].Quote);
        Assert.Equal(30, result.KeyPoints[1].StartSeconds);
        Assert.Equal(1, result.RemovedQuotes);
        Assert.Contains(result.Notes, n => n.Contains("quote", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_quote_made_only_of_punctuation_is_removed()
    {
        var result = Check([P(0, quote: "...!?"), P(100), P(300)]);

        Assert.Null(result.KeyPoints[0].Quote);
    }

    [Fact]
    public void Blank_quotes_become_none_without_counting_as_removed()
    {
        var result = Check([P(0, quote: "  "), P(100), P(300)]);

        Assert.Null(result.KeyPoints[0].Quote);
        Assert.Equal(0, result.RemovedQuotes);
    }

    [Fact]
    public void Non_ascii_quotes_compare_case_insensitively()
    {
        var transcript = new List<TranscriptSegment> { new(0, 5, "Größe und Maß – ÜBERALL!") };

        var result = FaithfulnessChecker.Check([P(0, quote: "größe und maß überall")], Verdict.Watch, transcript, 60, 15);

        Assert.NotNull(result.KeyPoints[0].Quote);
    }

    [Fact]
    public void Too_few_remaining_key_points_signals_a_retry()
    {
        var result = Check([P(0), P(100), P(900), P(950)]);

        Assert.Equal(2, result.KeyPoints.Count);
        Assert.True(result.NeedsRetry);
    }

    [Fact]
    public void A_short_video_needs_only_one_key_point()
    {
        var result = Check([P(5), P(500)], duration: 60);

        Assert.Single(result.KeyPoints);
        Assert.False(result.NeedsRetry);
    }

    [Fact]
    public void No_key_points_left_always_signals_a_retry()
    {
        var result = Check([P(5000)], duration: 60);

        Assert.Empty(result.KeyPoints);
        Assert.True(result.NeedsRetry);
    }

    [Fact]
    public void A_skim_verdict_with_valid_jump_targets_passes()
    {
        var result = Check([P(0), P(100, jump: true), P(300)], Verdict.Skim);

        Assert.Equal([false, true, false], result.KeyPoints.Select(k => k.WorthJumpingTo));
        Assert.False(result.NeedsRetry);
    }

    [Fact]
    public void A_skim_verdict_whose_only_jump_target_was_dropped_signals_a_retry()
    {
        var result = Check([P(0), P(100), P(300), P(5000, jump: true)], Verdict.Skim);

        Assert.True(result.NeedsRetry);
    }

    [Fact]
    public void Jump_flags_on_a_non_skim_verdict_are_cleared()
    {
        var result = Check([P(0, jump: true), P(100), P(300)], Verdict.Watch);

        Assert.All(result.KeyPoints, k => Assert.False(k.WorthJumpingTo));
        Assert.False(result.NeedsRetry);
    }

    [Fact]
    public void An_unknown_duration_uses_the_end_of_the_captions_as_the_limit()
    {
        var result = Check([P(0), P(100), P(300), P(595), P(9000)], duration: null);

        Assert.DoesNotContain(result.KeyPoints, k => k.StartSeconds == 9000);
        Assert.Contains(result.KeyPoints, k => k.StartSeconds == 590);
    }

    [Fact]
    public void Checked_key_points_satisfy_the_gist_invariants()
    {
        var result = Check([P(3, quote: "ship it"), P(111), P(299), P(301)], Verdict.Watch);

        var gist = Gist.Create("item", "en", "tl;dr", Verdict.Watch, "because", "everyone", result.KeyPoints, [], "p", "m", DateTimeOffset.UnixEpoch, 600);

        Assert.Equal(4, gist.KeyPoints.Count);
    }
}
