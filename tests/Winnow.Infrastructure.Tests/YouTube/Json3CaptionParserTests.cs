using Winnow.Core.Transcripts;
using Winnow.Infrastructure.YouTube;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.YouTube;

public sealed class Json3CaptionParserTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(RepoPaths.YouTubeFixtures, name));

    private static string Events(params string[] events) => $$"""{"wireMagic":"pb3","events":[{{string.Join(',', events)}}]}""";

    [Fact]
    public void Human_captions_become_timed_segments()
    {
        var segments = Json3CaptionParser.Parse(Fixture("iG9CE55wbtY.en.json3"));

        Assert.Equal(100, segments.Count);
        Assert.Equal(new TranscriptSegment(27.103, 2.575, "Good morning. How are you?"), segments[0]);
        Assert.Equal(29.702, segments[1].StartSeconds, 3);
        Assert.Equal(1.403, segments[1].DurationSeconds, 3);
        Assert.All(segments, s => Assert.False(string.IsNullOrWhiteSpace(s.Text)));
    }

    [Fact]
    public void Segments_are_sorted_by_start_and_valid_for_a_transcript()
    {
        var segments = Json3CaptionParser.Parse(Fixture("kaf51btxK2A.de-DE-A98L2PYZtXg.json3"));

        Assert.Equal(segments.OrderBy(s => s.StartSeconds), segments);
        var transcript = Transcript.Create("item", "de-DE", TranscriptKind.Human, segments);
        Assert.Equal(segments.Sum(s => s.Text.Length), transcript.CharacterCount);
        Assert.Contains("Tankrabatt", segments[1].Text);
    }

    [Fact]
    public void Auto_captions_skip_window_definitions_and_newline_only_append_events()
    {
        var segments = Json3CaptionParser.Parse(Fixture("C961WfHIkk4.en-orig.json3"));

        Assert.DoesNotContain(segments, s => string.IsNullOrWhiteSpace(s.Text));
        Assert.DoesNotContain(segments, s => s.Text.Contains('\n'));
        Assert.Equal("[Applause]", segments[0].Text);
        Assert.Equal(0.98, segments[0].StartSeconds, 3);
        Assert.Contains(segments, s => s.Text == "[Music]");
    }

    [Fact]
    public void Word_level_segs_are_merged_and_embedded_newlines_collapsed()
    {
        var json = Events("""{"tStartMs":1000,"dDurationMs":2000,"segs":[{"utf8":"hello"},{"utf8":" big","tOffsetMs":400},{"utf8":"\nworld ","tOffsetMs":800}]}""");

        var segments = Json3CaptionParser.Parse(json);

        Assert.Equal([new TranscriptSegment(1, 2, "hello big world")], segments);
    }

    [Fact]
    public void Events_arriving_out_of_order_are_sorted_by_start()
    {
        var json = Events(
            """{"tStartMs":5000,"dDurationMs":1000,"segs":[{"utf8":"second"}]}""",
            """{"tStartMs":1000,"dDurationMs":1000,"segs":[{"utf8":"first"}]}""");

        var segments = Json3CaptionParser.Parse(json);

        Assert.Equal(["first", "second"], segments.Select(s => s.Text));
    }

    [Fact]
    public void A_rolling_repeat_of_the_previous_line_is_dropped_and_extends_it()
    {
        var json = Events(
            """{"tStartMs":1000,"dDurationMs":2000,"segs":[{"utf8":"same line"}]}""",
            """{"tStartMs":2000,"dDurationMs":2500,"segs":[{"utf8":"same line"}]}""",
            """{"tStartMs":9000,"dDurationMs":1000,"segs":[{"utf8":"same line"}]}""");

        var segments = Json3CaptionParser.Parse(json);

        Assert.Equal(2, segments.Count);
        Assert.Equal(new TranscriptSegment(1, 3.5, "same line"), segments[0]);
        Assert.Equal(9, segments[1].StartSeconds);
    }

    [Fact]
    public void A_missing_duration_is_zero_and_events_without_segs_are_skipped()
    {
        var json = Events("""{"tStartMs":4000,"segs":[{"utf8":"no duration"}]}""", """{"tStartMs":5000,"dDurationMs":10}""");

        var segments = Json3CaptionParser.Parse(json);

        Assert.Equal([new TranscriptSegment(4, 0, "no duration")], segments);
    }

    [Fact]
    public void A_file_with_no_speech_events_gives_an_empty_list()
    {
        Assert.Empty(Json3CaptionParser.Parse(Events()));
        Assert.Empty(Json3CaptionParser.Parse("""{"wireMagic":"pb3"}"""));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"events":"nope"}""")]
    public void Malformed_input_throws_a_format_exception(string json)
    {
        Assert.Throws<FormatException>(() => Json3CaptionParser.Parse(json));
    }
}
