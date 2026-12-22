using Winnow.Core.Items;

namespace Winnow.Core.Taste;

/// <summary>
/// Chooses the ratings that a verdict is given (003 FR-019, FR-020): all of them up to a limit; beyond it those of the same maker, then those of
/// the same kind of content and a similar length, then the newest. The same ratings always give the same choice.
/// </summary>
public static class RatingSelector
{
    /// <returns>Newest first, and never the item's own.</returns>
    public static IReadOnlyList<RatedItem> Select(Item item, IEnumerable<RatedItem> ratings, int limit)
    {
        var others = NewestFirst(ratings.Where(r => r.Item.Id != item.Id)).ToList();
        return others.Count <= limit
            ? others
            : [.. NewestFirst(others.OrderBy(r => Distance(item, r.Item)).Take(limit))]; // OrderBy is stable: newest first within each group
    }

    private static IEnumerable<RatedItem> NewestFirst(IEnumerable<RatedItem> ratings) =>
        ratings.OrderByDescending(r => r.Rating.RatedAt).ThenByDescending(r => r.Rating.Id, StringComparer.Ordinal);

    private static int Distance(Item item, Item rated) =>
        SameMaker(item, rated) ? 0 : item.ContentKind == rated.ContentKind && SimilarLength(item.DurationSeconds, rated.DurationSeconds) ? 1 : 2;

    private static bool SameMaker(Item a, Item b) =>
        a.ChannelUrl is not null && b.ChannelUrl is not null
            ? a.ChannelUrl == b.ChannelUrl
            : a.ChannelName is not null && string.Equals(a.ChannelName, b.ChannelName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Between half and twice as long. An unknown length is similar to nothing.</summary>
    private static bool SimilarLength(int? seconds, int? rated) => rated * 2L >= seconds && rated <= seconds * 2L;
}
