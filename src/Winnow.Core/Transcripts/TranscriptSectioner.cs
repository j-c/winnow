namespace Winnow.Core.Transcripts;

/// <summary>A run of whole caption segments that fits in one model call.</summary>
public sealed record TranscriptSection(int Index, IReadOnlyList<TranscriptSegment> Segments)
{
    public double StartSeconds => Segments[0].StartSeconds;

    public double EndSeconds => Segments[^1].EndSeconds;
}

/// <summary>
/// Splits a transcript into sections that fit a model's input limit (FR-015, FR-015a, research R4).
/// Splits only between caption segments, so timestamps stay exact. Sizes are estimated in characters.
/// </summary>
public static class TranscriptSectioner
{
    /// <summary>Tokens reserved for instructions, schema and framing around the transcript text.</summary>
    public const int PromptOverheadTokens = 1500;

    /// <summary>Characters a segment costs beyond its text: the <c>[seconds] </c> prefix and the line break.</summary>
    public const int PerSegmentOverheadCharacters = 10;

    /// <summary>The most transcript characters one call may carry, leaving room for the prompt and the output.</summary>
    public static int MaxSectionCharacters(int inputTokenLimit, int maxOutputTokens, double charsPerToken)
    {
        var tokens = inputTokenLimit - maxOutputTokens - PromptOverheadTokens;
        if (tokens <= 0)
        {
            throw new InvalidOperationException(
                $"InputTokenLimit {inputTokenLimit} is too small for {maxOutputTokens} output tokens plus {PromptOverheadTokens} tokens of prompt.");
        }

        return (int)(tokens * charsPerToken);
    }

    public static int EstimateCharacters(IEnumerable<TranscriptSegment> segments) => segments.Sum(Cost);

    public static IReadOnlyList<TranscriptSection> Split(IReadOnlyList<TranscriptSegment> segments, int maxCharacters)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCharacters, 1);
        var sections = new List<TranscriptSection>();
        var current = new List<TranscriptSegment>();
        var size = 0;
        foreach (var segment in segments)
        {
            var cost = Cost(segment);
            if (current.Count > 0 && size + cost > maxCharacters)
            {
                sections.Add(new TranscriptSection(sections.Count, current));
                current = [];
                size = 0;
            }

            current.Add(segment);
            size += cost;
        }

        if (current.Count > 0)
        {
            sections.Add(new TranscriptSection(sections.Count, current));
        }

        return sections;
    }

    private static int Cost(TranscriptSegment segment) => segment.Text.Length + PerSegmentOverheadCharacters;
}
