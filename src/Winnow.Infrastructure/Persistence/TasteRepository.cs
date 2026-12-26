using Microsoft.EntityFrameworkCore;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Taste;

namespace Winnow.Infrastructure.Persistence;

public sealed class TasteRepository(IDbContextFactory<WinnowDbContext> factory) : ITasteRepository
{
    public async Task AddSuggestionAsync(Suggestion suggestion, TasteText taste, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Suggestions.Add(suggestion);
        await db.SaveChangesAsync(cancellationToken);
        await KeepTasteTextAsync(taste, cancellationToken);
    }

    public async Task<Suggestion?> GetSuggestionAsync(string itemId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Suggestions.AsNoTracking()
            .Where(s => s.ItemId == itemId && !s.OfEarlierGist)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Suggestion>> GetSuggestionsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var found = await db.Suggestions.AsNoTracking().Where(s => itemIds.Contains(s.ItemId)).ToListAsync(cancellationToken);
        return found.GroupBy(s => s.ItemId)
            .Select(Suggestion.Current)
            .OfType<Suggestion>()
            .ToDictionary(s => s.ItemId);
    }

    public async Task<Suggestion?> GetSuggestionByIdAsync(string id, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Suggestions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<Rating?> GetRatingAsync(string itemId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Ratings.AsNoTracking().SingleOrDefaultAsync(r => r.ItemId == itemId, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Rating>> GetRatingsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Ratings.AsNoTracking().Where(r => itemIds.Contains(r.ItemId)).ToDictionaryAsync(r => r.ItemId, cancellationToken);
    }

    public async Task SaveRatingAsync(Rating rating, bool isNew, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Entry(rating).State = isNew ? EntityState.Added : EntityState.Modified;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (isNew && db.Ratings.Any(r => r.ItemId == rating.ItemId))
        {
            // Two taps at the same moment: the other one made the rating, and this one is the later word on it.
            db.ChangeTracker.Clear();
            var stored = await db.Ratings.SingleAsync(r => r.ItemId == rating.ItemId, cancellationToken);
            stored.Rate(rating.Verdict, rating.SuggestionId, rating.RatedAt);
            stored.Explain(rating.Reasons, rating.Words);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<bool> DeleteRatingAsync(string itemId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Ratings.Where(r => r.ItemId == itemId).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public async Task<bool> RemoveKeepingRatingAsync(string itemId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var removed = await db.Items
            .Where(i => i.Id == itemId && db.Ratings.Any(r => r.ItemId == itemId))
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(i => i.RemovedAt, at)
                    .SetProperty(i => i.SubmittedUrl, i => "https://www.youtube.com/watch?v=" + i.VideoId)
                    .SetProperty(i => i.ThumbnailUrl, (string?)null)
                    .SetProperty(i => i.PublishedAt, (DateOnly?)null)
                    .SetProperty(i => i.SuggestionState, SuggestionState.Ready)
                    .SetProperty(i => i.ReprocessState, ReprocessState.None)
                    .SetProperty(i => i.ReprocessFailure, (FailureCode?)null)
                    .SetProperty(i => i.ReprocessAttempts, 0)
                    .SetProperty(i => i.ReprocessAfter, (DateTimeOffset?)null)
                    .SetProperty(i => i.LeaseOwner, (string?)null)
                    .SetProperty(i => i.LeaseExpiresAt, (DateTimeOffset?)null),
                cancellationToken);
        if (removed == 0)
        {
            return false;
        }

        await db.LlmCalls.Where(c => c.ItemId == itemId).ExecuteUpdateAsync(set => set.SetProperty(c => c.ItemId, (string?)null), cancellationToken);
        await db.GistTags.Where(t => t.GistItemId == itemId).ExecuteDeleteAsync(cancellationToken); // the library forgets them (005 FR-010)
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task AdoptKeptRatingAsync(string itemId, string videoId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var kept = await db.Items.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.VideoId == videoId && i.RemovedAt != null)
            .Select(i => new { i.Id, i.WatchedAt })
            .FirstOrDefaultAsync(cancellationToken);
        if (kept is null)
        {
            return;
        }

        var answered = await db.Ratings.Where(r => r.ItemId == kept.Id).Select(r => r.SuggestionId).FirstOrDefaultAsync(cancellationToken);
        await db.Suggestions.Where(s => s.Id == answered)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.ItemId, itemId).SetProperty(s => s.OfEarlierGist, true), cancellationToken);
        await db.Ratings.Where(r => r.ItemId == kept.Id).ExecuteUpdateAsync(set => set.SetProperty(r => r.ItemId, itemId), cancellationToken);
        await db.Items.Where(i => i.Id == itemId).ExecuteUpdateAsync(set => set.SetProperty(i => i.WatchedAt, i => i.WatchedAt ?? kept.WatchedAt), cancellationToken);
        await db.Items.IgnoreQueryFilters().Where(i => i.Id == kept.Id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RatedItem>> ListRatedAsync(IReadOnlyCollection<string>? ids, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var ratings = await db.Ratings.AsNoTracking().Where(r => ids == null || ids.Contains(r.Id)).ToListAsync(cancellationToken);
        string[] itemIds = [.. ratings.Select(r => r.ItemId)];
        string[] suggestionIds = [.. ratings.Select(r => r.SuggestionId).OfType<string>()];
        var items = await db.Items.IgnoreQueryFilters().AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);
        var gists = await db.Gists.AsNoTracking().Include(g => g.KeyPoints.OrderBy(k => k.Ordinal)).Where(g => itemIds.Contains(g.ItemId)).ToDictionaryAsync(g => g.ItemId, cancellationToken);
        var answered = await db.Suggestions.AsNoTracking().Where(s => suggestionIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);
        return [.. from rating in ratings
                   where gists.ContainsKey(rating.ItemId)
                   select new RatedItem(rating, items[rating.ItemId], gists[rating.ItemId], rating.SuggestionId is { } id ? answered.GetValueOrDefault(id) : null)];
    }

    public async Task<IReadOnlyList<string>> ListRatingIdsAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await NewestFirst(db.Ratings.AsNoTracking()).Select(r => r.Id).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RatedItem>> ListRatedPageAsync(RatingCursor? before, int limit, CancellationToken cancellationToken)
    {
        List<string> ids;
        await using (var db = await factory.CreateDbContextAsync(cancellationToken))
        {
            var ratings = db.Ratings.AsNoTracking();
            if (before is not null)
            {
                ratings = ratings.Where(r => r.RatedAt < before.RatedAt || (r.RatedAt == before.RatedAt && r.Id.CompareTo(before.Id) < 0));
            }

            ids = await NewestFirst(ratings).Take(limit).Select(r => r.Id).ToListAsync(cancellationToken);
        }

        return [.. (await ListRatedAsync(ids, cancellationToken)).OrderBy(r => ids.IndexOf(r.Rating.Id))];
    }

    private static IQueryable<Rating> NewestFirst(IQueryable<Rating> ratings) => ratings.OrderByDescending(r => r.RatedAt).ThenByDescending(r => r.Id);

    public async Task<IReadOnlyList<Suggestion>> ListSuggestionsAsync(string itemId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Suggestions.AsNoTracking().Where(s => s.ItemId == itemId).OrderBy(s => s.Id).ToListAsync(cancellationToken);
    }

    public async Task<bool> ForgetRatingAsync(string ratingId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var itemId = await db.Ratings.Where(r => r.Id == ratingId).Select(r => r.ItemId).SingleOrDefaultAsync(cancellationToken);
        if (itemId is null)
        {
            return false;
        }

        await db.Ratings.Where(r => r.Id == ratingId).ExecuteDeleteAsync(cancellationToken);
        await Removed(db).Where(i => i.Id == itemId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task ForgetAllRatingsAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.TasteChecks.ExecuteDeleteAsync(cancellationToken);
        await db.Ratings.ExecuteDeleteAsync(cancellationToken);
        await Removed(db).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Deleted gists that are only there because their rating was kept.</summary>
    private static IQueryable<Item> Removed(WinnowDbContext db) => db.Items.IgnoreQueryFilters().Where(i => i.RemovedAt != null);

    public async Task<TasteDescription?> GetDescriptionAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.TasteDescriptions.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
    }

    public async Task SaveDescriptionAsync(TasteDescription description, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.TasteDescriptions.ExecuteDeleteAsync(cancellationToken);
        db.TasteDescriptions.Add(description);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteDescriptionAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.TasteDescriptions.ExecuteDeleteAsync(cancellationToken);
        await db.TasteTexts.Where(t => t.IsOwners).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<TasteText?> GetTasteTextAsync(string hash, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.TasteTexts.AsNoTracking().SingleOrDefaultAsync(t => t.Hash == hash, cancellationToken);
    }

    /// <summary>
    /// Keeps each text once. Two workers may store the same one at the same moment; then the other one has done the work. A text of the owner's
    /// that they reset while the verdict was being made must not come back (SC-009).
    /// </summary>
    public async Task KeepTasteTextAsync(TasteText taste, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (await db.TasteTexts.AnyAsync(t => t.Hash == taste.Hash, cancellationToken)
            || (taste.IsOwners && !await db.TasteDescriptions.AnyAsync(cancellationToken)))
        {
            return;
        }

        db.TasteTexts.Add(taste);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (db.TasteTexts.AsNoTracking().Any(t => t.Hash == taste.Hash))
        {
        }
    }
}
