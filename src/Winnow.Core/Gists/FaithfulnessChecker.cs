using System.Globalization;
using System.Text;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Gists;

/// <param name="KeyPoints">Key points that passed: timestamps snapped, unverifiable quotes removed.</param>
/// <param name="NeedsRetry">Too few key points survived (or a Skim has no jump target left): ask the model again.</param>
/// <param name="MissingJumpTarget">The key points are fine, but the verdict is Skim and none of them is marked as worth jumping to.</param>
/// <param name="Notes">Human-readable record of what was changed, for the job log. Never contains transcript text.</param>
public sealed record FaithfulnessResult(
    IReadOnlyList<KeyPointDraft> KeyPoints,
    int DroppedKeyPoints,
    int RemovedQuotes,
    bool NeedsRetry,
    bool MissingJumpTarget,
    IReadOnlyList<string> Notes);

/// <summary>
/// Deterministic checks on model output before it is stored (Principle IV, FR-013, FR-014, research R5).
/// Prompts alone cannot guarantee faithfulness; this code can.
/// </summary>
public static class FaithfulnessChecker
{
    public static FaithfulnessResult Check(
        IReadOnlyList<KeyPointDraft> drafts,
        Verdict verdict,
        IReadOnlyList<TranscriptSegment> segments,
        int? durationSeconds,
        int toleranceSeconds)
    {
        var limit = durationSeconds ?? (int)Math.Ceiling(segments.Count == 0 ? 0 : segments.Max(s => s.EndSeconds));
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

            kept.Add(draft with { StartSeconds = snapped.Value, Quote = quote, WorthJumpingTo = verdict == Verdict.Skim && draft.WorthJumpingTo });
        }

        var tooFew = kept.Count < Gist.MinimumKeyPoints(durationSeconds);
        var missingJumpTarget = !tooFew && verdict == Verdict.Skim && !kept.Any(k => k.WorthJumpingTo);
        if (missingJumpTarget)
        {
            notes.Add("The verdict is skim, but no remaining key point is marked as worth jumping to.");
        }

        return new FaithfulnessResult(kept, dropped, removedQuotes, tooFew || missingJumpTarget, missingJumpTarget, notes);
    }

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
