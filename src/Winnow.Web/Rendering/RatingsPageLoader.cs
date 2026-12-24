using Winnow.Core.Abstractions;
using Winnow.Core.Taste;

namespace Winnow.Web.Rendering;

/// <summary>One page of the owner's ratings, newest first, and the cursor for the next (003 FR-026).</summary>
public sealed record RatingsPage(IReadOnlyList<RatedItem> Ratings, string? NextCursor);

public sealed class RatingsPageLoader(ITasteRepository taste)
{
    public async Task<RatingsPage> LoadAsync(RatingCursor? before, int limit, CancellationToken cancellationToken)
    {
        // One extra tells whether there is another page.
        var found = await taste.ListRatedPageAsync(before, limit + 1, cancellationToken);
        var last = found.Count > limit ? found[limit - 1].Rating : null;
        return new RatingsPage([.. found.Take(limit)], last is null ? null : new RatingCursor(last.RatedAt, last.Id).Encode());
    }
}
