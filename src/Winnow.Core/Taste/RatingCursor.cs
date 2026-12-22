using System.Globalization;

namespace Winnow.Core.Taste;

/// <summary>
/// The page marker for the list of ratings, newest first: when the last one on the page was given, and its ID. It stays valid when that
/// rating is removed meanwhile.
/// </summary>
public sealed record RatingCursor(DateTimeOffset RatedAt, string Id)
{
    public const int DefaultPageSize = 20;
    private const string Prefix = "r1";

    public string Encode() => string.Create(CultureInfo.InvariantCulture, $"{Prefix}.{RatedAt.UtcTicks}.{Id}");

    /// <summary>False for anything that <see cref="Encode"/> did not produce.</summary>
    public static bool TryDecode(string? text, out RatingCursor? cursor)
    {
        var parts = text?.Split('.') ?? [];
        cursor = parts.Length == 3 && parts[0] == Prefix && parts[2].Length == 26 && parts[2].All(char.IsAsciiLetterOrDigit)
            && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) && ticks <= DateTimeOffset.MaxValue.UtcTicks
            ? new RatingCursor(new DateTimeOffset(ticks, TimeSpan.Zero), parts[2])
            : null;
        return cursor is not null;
    }
}
