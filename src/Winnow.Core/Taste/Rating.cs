using System.Text.Json.Serialization;
using Winnow.Core.Gists;

namespace Winnow.Core.Taste;

/// <summary>The ready-made reasons for a rating, each one tap (003 FR-002).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<RatingReason>))]
public enum RatingReason
{
    GistWasEnough,
    NeededTheDetail,
    NotMyInterest,
    EntertainmentOnly,
}

/// <summary>
/// What the owner says the verdict on an item should have been. One for each item; it outlives the item unless the owner wants it
/// forgotten (003 FR-003, FR-008). Whether the owner agrees with Winnow is not stored: it follows from the suggestion it answers.
/// </summary>
public sealed class Rating
{
    public const int MaxWordsLength = 500;

    private Rating()
    {
    }

    public string Id { get; private set; } = string.Empty;

    public string ItemId { get; private set; } = string.Empty;

    public Verdict Verdict { get; private set; }

    public IReadOnlyList<RatingReason> Reasons { get; private set; } = [];

    /// <summary>The reason in the owner's own words.</summary>
    public string? Words { get; private set; }

    /// <summary>The suggestion that was on the screen when the verdict was given; null when there was none.</summary>
    public string? SuggestionId { get; private set; }

    /// <summary>When the verdict was last given. A reason added later does not move it.</summary>
    public DateTimeOffset RatedAt { get; private set; }

    public static Rating Create(string id, string itemId, Verdict verdict, string? suggestionId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        return new Rating { Id = id, ItemId = itemId, Verdict = verdict, SuggestionId = suggestionId, RatedAt = now };
    }

    /// <summary>Gives the verdict again. The same one about the same suggestion is nothing new.</summary>
    public void Rate(Verdict verdict, string? suggestionId, DateTimeOffset now)
    {
        if (verdict == Verdict && suggestionId == SuggestionId)
        {
            return;
        }

        Verdict = verdict;
        SuggestionId = suggestionId;
        RatedAt = now;
    }

    /// <summary>Replaces the reasons. None is needed.</summary>
    public void Explain(IEnumerable<RatingReason> reasons, string? words)
    {
        var text = string.IsNullOrWhiteSpace(words) ? null : words.Trim();
        if (text?.Length > MaxWordsLength)
        {
            throw new ArgumentException($"A reason has at most {MaxWordsLength} characters.", nameof(words));
        }

        Reasons = [.. reasons.Distinct().Order()];
        Words = text;
    }
}
