using Winnow.Core.Abstractions;
using Winnow.Core.Taste;

namespace Winnow.Web.Api;

/// <summary>One page of the owner's ratings, newest first, and the cursor for the next (003 FR-026).</summary>
/// <param name="Total">How many ratings there are in all.</param>
public sealed record RatingsPage(IReadOnlyList<RatedItem> Ratings, int Total, string? NextCursor);

public sealed class RatingsPageLoader(ITasteRepository taste)
{
    public async Task<RatingsPage> LoadAsync(RatingCursor? before, int limit, CancellationToken cancellationToken)
    {
        // One extra tells whether there is another page.
        var found = await taste.ListRatedPageAsync(before, limit + 1, cancellationToken);
        var last = found.Count > limit ? found[limit - 1].Rating : null;
        var total = (await taste.ListRatingIdsAsync(cancellationToken)).Count;
        return new RatingsPage([.. found.Take(limit)], total, last is null ? null : new RatingCursor(last.RatedAt, last.Id).Encode());
    }
}
