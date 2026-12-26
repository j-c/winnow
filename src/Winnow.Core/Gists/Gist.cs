using Winnow.Core.Tags;

namespace Winnow.Core.Gists;

/// <summary>
/// What a source says (FR-012 – FR-019), never what somebody should think of it: the verdict is a <c>Suggestion</c> (003 FR-013).
/// Invariants are enforced on creation, and nothing changes afterwards, except that an older gist can get its additions once and that
/// the tags are given when the text is finished.
/// </summary>
public sealed class Gist
{
    public const int MaxKeyPoints = 12;
    public const int MinKeyPoints = 3;
    public const int ShortVideoSeconds = 180;

    private readonly List<KeyPoint> _keyPoints = [];
    private readonly List<GistTag> _tags = [];

    private Gist()
    {
    }

    public string ItemId { get; private set; } = string.Empty;

    public string Language { get; private set; } = string.Empty;

    public string Tldr { get; private set; } = string.Empty;

    public string Audience { get; private set; } = string.Empty;

    public Completeness Completeness { get; private set; }

    public IReadOnlyList<TimeRange> UncoveredRanges { get; private set; } = [];

    public string Provider { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<KeyPoint> KeyPoints => _keyPoints;

    /// <summary>
    /// What watching adds beyond the gist, in the order of the source. Null: never made (a gist from before spec 003).
    /// Empty: made, and watching adds nothing (003 FR-012).
    /// </summary>
    public IReadOnlyList<Addition>? Additions { get; private set; }

    /// <summary>Its subjects, from the particular to the general. A gist without any is complete all the same (005 FR-008).</summary>
    public IReadOnlyList<GistTag> Tags => _tags;

    public static Gist Create(
        string itemId,
        string language,
        string tldr,
        string audience,
        IReadOnlyList<KeyPointDraft> keyPoints,
        IReadOnlyList<TimeRange> uncoveredRanges,
        IReadOnlyList<Addition>? additions,
        string provider,
        string model,
        DateTimeOffset createdAt,
        int? videoDurationSeconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(tldr);
        ArgumentException.ThrowIfNullOrWhiteSpace(audience);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);

        ValidateKeyPoints(keyPoints, videoDurationSeconds);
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
            Audience = audience.Trim(),
            Completeness = ranges.Count > 0 ? Completeness.Partial : Completeness.Full,
            UncoveredRanges = ranges,
            Additions = additions is null ? null : InOrder(additions),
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

    /// <summary>Gives a gist from before spec 003 its additions. Possible once; everything else in the gist stays as it is (003 FR-017).</summary>
    public void AddAdditions(IReadOnlyList<Addition> additions)
    {
        if (Additions is not null)
        {
            throw new InvalidOperationException($"The gist of item {ItemId} already has its additions.");
        }

        Additions = InOrder(additions);
    }

    /// <summary>Gives the gist these tags in place of the ones it has.</summary>
    public void SetTags(IReadOnlyList<string> names)
    {
        var tags = GistTag.For(ItemId, names);
        _tags.Clear();
        _tags.AddRange(tags);
    }

    /// <summary>Short (or unknown-length) videos need one key point; longer ones need <see cref="MinKeyPoints"/>.</summary>
    public static int MinimumKeyPoints(int? durationSeconds) =>
        durationSeconds is null or < ShortVideoSeconds ? 1 : MinKeyPoints;

    private static void ValidateKeyPoints(IReadOnlyList<KeyPointDraft> keyPoints, int? durationSeconds)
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
    }

    private static List<Addition> InOrder(IReadOnlyList<Addition> additions)
    {
        if (additions.Count > Addition.MaxCount)
        {
            throw new ArgumentException($"A gist has at most {Addition.MaxCount} additions, not {additions.Count}.", nameof(additions));
        }

        if (additions.Any(a => a.StartSeconds < 0 || string.IsNullOrWhiteSpace(a.What) || a.What.Length > Addition.MaxTextLength))
        {
            throw new ArgumentException("An addition needs a start and a short text.", nameof(additions));
        }

        return [.. additions.OrderBy(a => a.StartSeconds)];
    }
}
