namespace Winnow.Core.Gists;

/// <summary>The result for a completed item (FR-012 – FR-019). Invariants are enforced on creation.</summary>
public sealed class Gist
{
    public const int MaxKeyPoints = 12;
    public const int MinKeyPoints = 3;
    public const int ShortVideoSeconds = 180;

    private readonly List<KeyPoint> _keyPoints = [];

    private Gist()
    {
    }

    public string ItemId { get; private set; } = string.Empty;

    public string Language { get; private set; } = string.Empty;

    public string Tldr { get; private set; } = string.Empty;

    public Verdict Verdict { get; private set; }

    public string VerdictReason { get; private set; } = string.Empty;

    public string Audience { get; private set; } = string.Empty;

    public Completeness Completeness { get; private set; }

    public IReadOnlyList<TimeRange> UncoveredRanges { get; private set; } = [];

    public string Provider { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<KeyPoint> KeyPoints => _keyPoints;

    public static Gist Create(
        string itemId,
        string language,
        string tldr,
        Verdict verdict,
        string verdictReason,
        string audience,
        IReadOnlyList<KeyPointDraft> keyPoints,
        IReadOnlyList<TimeRange> uncoveredRanges,
        string provider,
        string model,
        DateTimeOffset createdAt,
        int? videoDurationSeconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(tldr);
        ArgumentException.ThrowIfNullOrWhiteSpace(verdictReason);
        ArgumentException.ThrowIfNullOrWhiteSpace(audience);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);

        ValidateKeyPoints(keyPoints, verdict, videoDurationSeconds);
        foreach (var range in uncoveredRanges)
        {
            TimeRange.Validate(range);
        }

        var ranges = uncoveredRanges.OrderBy(r => r.StartSeconds).ToList();
        var gist = new Gist
        {
            ItemId = itemId,
            Language = language,
            Tldr = tldr.Trim(),
            Verdict = verdict,
            VerdictReason = verdictReason.Trim(),
            Audience = audience.Trim(),
            Completeness = ranges.Count > 0 ? Completeness.Partial : Completeness.Full,
            UncoveredRanges = ranges,
            Provider = provider,
            Model = model,
            CreatedAt = createdAt,
        };

        var ordinal = 1;
        foreach (var draft in keyPoints.OrderBy(k => k.StartSeconds))
        {
            gist._keyPoints.Add(KeyPoint.From(itemId, ordinal++, draft));
        }

        return gist;
    }

    /// <summary>Short (or unknown-length) videos need one key point; longer ones need <see cref="MinKeyPoints"/>.</summary>
    public static int MinimumKeyPoints(int? durationSeconds) =>
        durationSeconds is null or < ShortVideoSeconds ? 1 : MinKeyPoints;

    private static void ValidateKeyPoints(IReadOnlyList<KeyPointDraft> keyPoints, Verdict verdict, int? durationSeconds)
    {
        var min = MinimumKeyPoints(durationSeconds);
        if (keyPoints.Count < min || keyPoints.Count > MaxKeyPoints)
        {
            throw new ArgumentException($"A gist needs {min}–{MaxKeyPoints} key points, not {keyPoints.Count}.", nameof(keyPoints));
        }

        foreach (var point in keyPoints)
        {
            if (string.IsNullOrWhiteSpace(point.Text))
            {
                throw new ArgumentException("Key point text cannot be blank.", nameof(keyPoints));
            }

            if (point.StartSeconds < 0 || (durationSeconds is { } duration && point.StartSeconds >= duration))
            {
                throw new ArgumentException($"Key point at {point.StartSeconds}s is outside the video.", nameof(keyPoints));
            }
        }

        var flagged = keyPoints.Count(k => k.WorthJumpingTo);
        if (verdict == Verdict.Skim && flagged == 0)
        {
            throw new ArgumentException("A Skim verdict needs at least one key point worth jumping to.", nameof(keyPoints));
        }

        if (verdict != Verdict.Skim && flagged > 0)
        {
            throw new ArgumentException("Only a Skim verdict may flag key points as worth jumping to.", nameof(keyPoints));
        }
    }
}
