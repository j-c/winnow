namespace Winnow.Core.Taste;

/// <summary>
/// The owner's own words about what is worth their time (003 FR-023): their part of the instructions for the verdict. There is one for the
/// whole copy of Winnow, and it is only stored once they wrote it; until then the default counts.
/// </summary>
public sealed class TasteDescription
{
    /// <summary>There is only one row.</summary>
    public const int OnlyId = 1;

    private TasteDescription()
    {
    }

    public int Id { get; private set; } = OnlyId;

    public string Text { get; private set; } = string.Empty;

    /// <summary>The default at the time the owner last saved. If today's is another one, Winnow says so (FR-025).</summary>
    public string EditedFromDefaultHash { get; private set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; private set; }

    public static TasteDescription Create(string text, string defaultText, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var trimmed = text.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, TasteText.MaxLength);
        return new TasteDescription { Text = trimmed, EditedFromDefaultHash = TasteText.HashOf(defaultText), UpdatedAt = now };
    }
}
