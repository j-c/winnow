using Winnow.Core.Transcripts;

namespace Winnow.Core.Tests.Transcripts;

public sealed class TranscriptSectionerTests
{
    private static List<TranscriptSegment> Segments(int count, int textLength = 100) =>
        [.. Enumerable.Range(0, count).Select(i => new TranscriptSegment(i * 5, 5, new string((char)('a' + (i % 26)), textLength)))];

    private static int Cost(TranscriptSegment s) => s.Text.Length + TranscriptSectioner.PerSegmentOverheadCharacters;

    [Fact]
    public void A_transcript_that_fits_is_one_section()
    {
        var segments = Segments(10);

        var sections = TranscriptSectioner.Split(segments, maxCharacters: segments.Sum(Cost));

        var only = Assert.Single(sections);
        Assert.Equal(segments, only.Segments);
        Assert.Equal(0, only.Index);
    }

    [Fact]
    public void A_longer_transcript_is_split_on_segment_boundaries_within_the_limit()
    {
        var segments = Segments(100);
        var max = Cost(segments[0]) * 12;

        var sections = TranscriptSectioner.Split(segments, max);

        Assert.True(sections.Count > 1);
        Assert.All(sections, s => Assert.True(s.Segments.Sum(Cost) <= max));
        Assert.Equal(Enumerable.Range(0, sections.Count), sections.Select(s => s.Index));
    }

    [Fact]
    public void No_segment_is_lost_duplicated_or_reordered()
    {
        var segments = Segments(257, textLength: 37);

        var sections = TranscriptSectioner.Split(segments, maxCharacters: 1000);

        Assert.Equal(segments, sections.SelectMany(s => s.Segments));
    }

    [Fact]
    public void Sections_are_filled_greedily()
    {
        var segments = Segments(10);
        var max = Cost(segments[0]) * 4;

        var sections = TranscriptSectioner.Split(segments, max);

        Assert.Equal([4, 4, 2], sections.Select(s => s.Segments.Count));
    }

    [Fact]
    public void A_single_oversized_segment_gets_its_own_section()
    {
        List<TranscriptSegment> segments =
        [
            new(0, 1, "short"),
            new(1, 1, new string('x', 5000)),
            new(2, 1, "short"),
        ];

        var sections = TranscriptSectioner.Split(segments, maxCharacters: 500);

        Assert.Equal([1, 1, 1], sections.Select(s => s.Segments.Count));
    }

    [Fact]
    public void A_section_reports_where_it_starts_and_ends()
    {
        var segments = Segments(6);

        var sections = TranscriptSectioner.Split(segments, Cost(segments[0]) * 3);

        Assert.Equal(0, sections[0].StartSeconds);
        Assert.Equal(15, sections[0].EndSeconds);
        Assert.Equal(15, sections[1].StartSeconds);
        Assert.Equal(30, sections[1].EndSeconds);
    }

    [Fact]
    public void An_empty_transcript_has_no_sections()
    {
        Assert.Empty(TranscriptSectioner.Split([], 1000));
    }

    [Fact]
    public void A_limit_that_cannot_hold_even_one_character_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TranscriptSectioner.Split(Segments(1), 0));
    }

    [Theory]
    [InlineData(100_000, 2_000, 3.0, 289_500)]
    [InlineData(8_000, 1_000, 3.0, 16_500)]
    [InlineData(32_000, 2_000, 2.0, 57_000)]
    public void The_character_budget_leaves_room_for_the_prompt_and_the_output(int inputTokens, int outputTokens, double charsPerToken, int expected)
    {
        Assert.Equal(expected, TranscriptSectioner.MaxSectionCharacters(inputTokens, outputTokens, charsPerToken));
    }

    [Fact]
    public void A_context_too_small_for_the_prompt_and_output_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => TranscriptSectioner.MaxSectionCharacters(2_000, 1_000, 3.0));
    }

    [Fact]
    public void The_estimate_counts_the_same_overhead_the_split_uses()
    {
        var segments = Segments(5);

        Assert.Equal(segments.Sum(Cost), TranscriptSectioner.EstimateCharacters(segments));
    }
}
