using System.Globalization;
using System.Text;
using Winnow.Core.Gists;
using Winnow.Core.Transcripts;

namespace Winnow.Evals;

/// <summary>One finding about a gist; <see cref="Passed"/> false means a person should look.</summary>
public sealed record EvalFinding(string Check, bool Passed, string Detail);

/// <summary>
/// Checks a gist against its source captions, independently of the pipeline's own faithfulness pass: the point of an
/// eval is to catch what that pass lets through (Principle IV).
/// </summary>
public static class EvalChecks
{
    public static IReadOnlyList<EvalFinding> Run(Gist gist, IReadOnlyList<TranscriptSegment> segments, int? durationSeconds, string expectedLanguage, int toleranceSeconds)
    {
        var findings = new List<EvalFinding>();
        var transcript = Normalise(string.Join(' ', segments.Select(s => s.Text)));
        var limit = durationSeconds ?? (int)Math.Ceiling(segments.Max(s => s.EndSeconds));

        var badQuotes = gist.KeyPoints.Where(k => k.Quote is { Length: > 0 } q && !transcript.Contains(Normalise(q), StringComparison.Ordinal)).Select(k => $"\"{k.Quote}\"").ToList();
        findings.Add(new("no invented quotes", badQuotes.Count == 0, badQuotes.Count == 0 ? "every quote is in the captions" : string.Join("; ", badQuotes)));

        var badTimes = gist.KeyPoints
            .Where(k => k.StartSeconds < 0 || k.StartSeconds >= limit || !segments.Any(s => Math.Abs(s.StartSeconds - k.StartSeconds) <= toleranceSeconds))
            .Select(k => $"{k.StartSeconds}s")
            .ToList();
        findings.Add(new("valid timestamps", badTimes.Count == 0, badTimes.Count == 0 ? $"all within the video and within {toleranceSeconds}s of a caption" : string.Join(", ", badTimes)));

        var ordered = gist.KeyPoints.Select(k => k.StartSeconds).SequenceEqual(gist.KeyPoints.Select(k => k.StartSeconds).Order());
        findings.Add(new("key points in video order", ordered, ordered ? "ordered by time" : "out of order"));

        var count = gist.KeyPoints.Count;
        findings.Add(new("key point count", count is >= Gist.MinKeyPoints and <= Gist.MaxKeyPoints || limit < Gist.ShortVideoSeconds, $"{count} key points"));

        var additions = gist.Additions ?? [];
        var badStarts = additions
            .Where(a => a.StartSeconds < 0 || a.StartSeconds >= limit || !segments.Any(s => Math.Abs(s.StartSeconds - a.StartSeconds) <= 1))
            .Select(a => $"{a.StartSeconds}s")
            .ToList();
        findings.Add(new(
            "what watching adds starts at captions, in order",
            badStarts.Count == 0 && additions.Select(a => a.StartSeconds).SequenceEqual(additions.Select(a => a.StartSeconds).Order()),
            badStarts.Count == 0 ? $"{additions.Count} parts, {additions.Count(a => a.Kind == AdditionKind.Substance)} of substance" : string.Join(", ", badStarts)));

        var coverageStated = gist.Completeness == Completeness.Full ? gist.UncoveredRanges.Count == 0 : gist.UncoveredRanges.Count > 0;
        findings.Add(new("coverage is stated honestly", coverageStated, gist.Completeness == Completeness.Full ? "full" : $"partial, missing {string.Join(", ", gist.UncoveredRanges.Select(r => $"{r.StartSeconds}-{r.EndSeconds}s"))}"));

        if (gist.Completeness == Completeness.Full && limit > 600)
        {
            var spread = gist.KeyPoints.Max(k => k.StartSeconds) >= limit * 0.6 && gist.KeyPoints.Min(k => k.StartSeconds) <= limit * 0.4;
            findings.Add(new("key points span the whole video", spread, $"first {gist.KeyPoints.Min(k => k.StartSeconds)}s, last {gist.KeyPoints.Max(k => k.StartSeconds)}s of {limit}s"));
        }

        findings.Add(new("written in the configured language", string.Equals(gist.Language.Split('-')[0], expectedLanguage.Split('-')[0], StringComparison.OrdinalIgnoreCase), gist.Language));
        return findings;
    }

    /// <summary>Kinds of video, and whom one is for: a tag names a subject (005 FR-002). Only whole tags count, "review" but not "literature review".</summary>
    private static readonly string[] NoSubjects =
        ["tutorial", "review", "comedy", "interview", "podcast", "documentary", "entertainment", "beginners", "beginner", "advanced", "education", "educational", "how to", "guide", "tips", "lecture", "keynote", "presentation"];

    /// <summary>What code can see of whether tags follow 005 FR-001 to FR-004. Whether they fit the gist is for a person (SC-005).</summary>
    public static IReadOnlyList<EvalFinding> RunTags(IReadOnlyList<string> tags, IReadOnlyList<string> dropped)
    {
        var kinds = tags.Where(NoSubjects.Contains).ToList();
        return
        [
            new("3 to 5 tags", tags.Count is >= 3 and <= 5, $"{tags.Count} tags"),
            new("every tag could be used", dropped.Count == 0, dropped.Count == 0 ? "none dropped" : "dropped: " + string.Join(", ", dropped)),
            new("tags name subjects", kinds.Count == 0, kinds.Count == 0 ? "no kind of video and no audience" : string.Join(", ", kinds)),
        ];
    }

    /// <summary>Lower case, letters and digits only, single spaces: captions and model quotes differ in punctuation and spacing.</summary>
    public static string Normalise(string text)
    {
        var builder = new StringBuilder(text.Length);
        var space = true;
        foreach (var c in text.ToLower(CultureInfo.InvariantCulture))
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(c);
                space = false;
            }
            else if (!space)
            {
                builder.Append(' ');
                space = true;
            }
        }

        return builder.ToString().Trim();
    }
}
