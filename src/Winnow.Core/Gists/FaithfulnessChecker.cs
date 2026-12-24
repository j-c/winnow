using System.Globalization;
using System.Text;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Gists;

/// <param name="KeyPoints">Key points that passed: timestamps snapped, unverifiable quotes removed.</param>
/// <param name="NeedsRetry">Too few key points survived: ask the model again.</param>
/// <param name="Notes">Human-readable record of what was changed, for the job log. Never contains transcript text.</param>
public sealed record FaithfulnessResult(
    IReadOnlyList<KeyPointDraft> KeyPoints,
    int DroppedKeyPoints,
    int RemovedQuotes,
    bool NeedsRetry,
    IReadOnlyList<string> Notes);

/// <param name="Additions">The parts that passed, in order, their starts snapped to captions.</param>
/// <param name="Notes">Human-readable record of what was dropped, for the job log. Never contains the text of a part.</param>
public sealed record AdditionsCheck(IReadOnlyList<Addition> Additions, IReadOnlyList<string> Notes);

/// <summary>
/// Deterministic checks on model output before it is stored (Principle IV, FR-013, FR-014, research R5).
/// Prompts alone cannot guarantee faithfulness; this code can.
/// </summary>
public static class FaithfulnessChecker
{
    public static FaithfulnessResult Check(
        IReadOnlyList<KeyPointDraft> drafts,
        IReadOnlyList<TranscriptSegment> segments,
        int? durationSeconds,
        int toleranceSeconds)
    {
        var limit = Limit(segments, durationSeconds);
        var normalisedTranscript = Normalise(string.Join(' ', segments.Select(s => s.Text)));
        var kept = new List<KeyPointDraft>();
        var notes = new List<string>();
        var dropped = 0;
        var removedQuotes = 0;

        foreach (var draft in drafts)
        {
            if (draft.StartSeconds < 0 || draft.StartSeconds >= limit)
            {
                dropped++;
                notes.Add($"Dropped a key point at {draft.StartSeconds}s: outside the video.");
                continue;
            }

            var snapped = Snap(draft.StartSeconds, segments, toleranceSeconds);
            if (snapped is null || snapped >= limit)
            {
                dropped++;
                notes.Add($"Dropped a key point at {draft.StartSeconds}s: no caption within {toleranceSeconds}s.");
                continue;
            }

            var quote = draft.Quote;
            if (string.IsNullOrWhiteSpace(quote))
            {
                quote = null;
            }
            else
            {
                var normalised = Normalise(quote);
                if (normalised.Length == 0 || !normalisedTranscript.Contains(normalised, StringComparison.Ordinal))
                {
                    quote = null;
                    removedQuotes++;
                    notes.Add($"Removed the quote of the key point at {snapped}s: it is not verbatim in the captions.");
                }
            }

            kept.Add(draft with { StartSeconds = snapped.Value, Quote = quote });
        }

        return new FaithfulnessResult(kept, dropped, removedQuotes, kept.Count < Gist.MinimumKeyPoints(durationSeconds), notes);
    }

    /// <summary>
    /// The same for what watching adds (003 FR-011): a part that does not start at a caption, that lies in a range the gist does not
    /// cover, or that has no usable text or kind is dropped. None left is a valid answer.
    /// </summary>
    public static AdditionsCheck CheckAdditions(
        IReadOnlyList<AdditionOutput> additions,
        IReadOnlyList<TranscriptSegment> segments,
        int? durationSeconds,
        int toleranceSeconds,
        IReadOnlyList<TimeRange> uncovered)
    {
        var limit = Limit(segments, durationSeconds);
        var kept = new List<Addition>();
        var notes = new List<string>();
        foreach (var addition in additions)
        {
            var text = addition.What?.Trim() ?? string.Empty;
            if (text.Length is 0 or > Addition.MaxTextLength || Kind(addition.Kind) is not { } kind)
            {
                notes.Add($"Dropped an addition at {addition.StartSeconds}s: no usable text or kind.");
                continue;
            }

            var inside = addition.StartSeconds >= 0 && addition.StartSeconds < limit;
            if (!inside || Snap(addition.StartSeconds, segments, toleranceSeconds) is not { } start || start >= limit)
            {
                notes.Add($"Dropped an addition at {addition.StartSeconds}s: not at a caption of the video.");
                continue;
            }

            if (uncovered.Any(r => start >= r.StartSeconds && start < r.EndSeconds))
            {
                notes.Add($"Dropped an addition at {start}s: the gist does not cover that part.");
                continue;
            }

            kept.Add(new Addition(start, text, kind));
        }

        return new AdditionsCheck([.. kept.OrderBy(a => a.StartSeconds).Take(Addition.MaxCount)], notes);
    }

    private static AdditionKind? Kind(string? kind) => kind switch
    {
        "substance" => AdditionKind.Substance,
        "filler" => AdditionKind.Filler,
        _ => null,
    };

    private static int Limit(IReadOnlyList<TranscriptSegment> segments, int? durationSeconds) =>
        durationSeconds ?? (int)Math.Ceiling(segments.Count == 0 ? 0 : segments.Max(s => s.EndSeconds));

    /// <summary>Start (whole seconds) of the nearest caption within the tolerance; the earlier one on a tie.</summary>
    private static int? Snap(int seconds, IReadOnlyList<TranscriptSegment> segments, int tolerance)
    {
        int? best = null;
        var bestDistance = double.MaxValue;
        foreach (var segment in segments)
        {
            var distance = Math.Abs(segment.StartSeconds - seconds);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = (int)Math.Floor(segment.StartSeconds);
            }
        }

        return best is not null && bestDistance <= tolerance ? best : null;
    }

    /// <summary>Lower-cases, turns punctuation and symbols into spaces, and collapses whitespace.</summary>
    private static string Normalise(string text)
    {
        var builder = new StringBuilder(text.Length);
        var lastWasSpace = true;
        foreach (var ch in text.ToLower(CultureInfo.InvariantCulture))
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                builder.Append(' ');
                lastWasSpace = true;
            }
        }

        return builder.ToString().TrimEnd();
    }
}
