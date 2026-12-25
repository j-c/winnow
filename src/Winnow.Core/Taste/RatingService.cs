using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;

namespace Winnow.Core.Taste;

/// <param name="SuggestionId">The suggestion the owner saw; null means the current one.</param>
/// <param name="Watched">Null leaves the item's watched mark as it is.</param>
public sealed record RatingInput(Verdict Verdict, IReadOnlyList<RatingReason> Reasons, string? Words, string? SuggestionId = null, bool? Watched = null);

public enum RateOutcome
{
    Rated,
    NotFound,
    NotFinished,

    /// <summary>The suggestion does not belong to this item, or the reason is too long.</summary>
    Invalid,
}

/// <summary>
/// The owner says what a verdict should have been (003 FR-001 to FR-007). Only this makes a rating: what the owner opens, deletes or
/// ignores never does. Every change is announced, so that no open page goes on showing, and saving, an older rating (004 FR-026).
/// </summary>
public sealed class RatingService(IItemRepository items, ITasteRepository taste, IItemEvents events, IIdGenerator ids, TimeProvider time)
{
    public async Task<RateOutcome> RateAsync(string itemId, RatingInput input, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(itemId, cancellationToken) is not { } item)
        {
            return RateOutcome.NotFound;
        }

        if (item.Status != ItemStatus.Done)
        {
            return RateOutcome.NotFinished;
        }

        return await SaveAsync(item, input, cancellationToken);
    }

    public async Task<bool> RemoveAsync(string itemId, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(itemId, cancellationToken) is not { } item || !await taste.DeleteRatingAsync(itemId, cancellationToken))
        {
            return false;
        }

        Announce(item);
        return true;
    }

    /// <summary>Forgets a rating from the list of ratings. When its gist was deleted, everything kept for it goes too (003 FR-026).</summary>
    public async Task<bool> ForgetAsync(string ratingId, CancellationToken cancellationToken)
    {
        if (await FindAsync(ratingId, cancellationToken) is not { } rated || !await taste.ForgetRatingAsync(ratingId, cancellationToken))
        {
            return false;
        }

        Announce(rated.Item);
        return true;
    }

    /// <summary>The owner opened the source from Winnow, or says whether they have seen it. Never a rating by itself (FR-005, FR-007).</summary>
    public async Task<bool> SetWatchedAsync(string itemId, bool watched, CancellationToken cancellationToken)
    {
        if (!await items.SetWatchedAsync(itemId, watched ? time.GetUtcNow() : null, cancellationToken))
        {
            return false;
        }

        events.Publish(new ItemChange(itemId, ItemChangeKind.Updated));
        return true;
    }

    /// <summary>Corrects a rating from the list of ratings, also when its gist was deleted (FR-026).</summary>
    public async Task<RateOutcome> CorrectAsync(string ratingId, RatingInput input, CancellationToken cancellationToken) =>
        await FindAsync(ratingId, cancellationToken) is { } rated
            ? await SaveAsync(rated.Item, input with { SuggestionId = input.SuggestionId ?? rated.Rating.SuggestionId }, cancellationToken)
            : RateOutcome.NotFound;

    private async Task<RatedItem?> FindAsync(string ratingId, CancellationToken ct) => (await taste.ListRatedAsync([ratingId], ct)).SingleOrDefault();

    /// <summary>No page shows a deleted gist, so nobody has to know about its rating.</summary>
    private void Announce(Item item)
    {
        if (item.RemovedAt is null)
        {
            events.Publish(new ItemChange(item.Id, ItemChangeKind.Updated));
        }
    }

    private async Task<RateOutcome> SaveAsync(Item item, RatingInput input, CancellationToken ct)
    {
        var itemId = item.Id;
        if (input.Words?.Trim().Length > Rating.MaxWordsLength)
        {
            return RateOutcome.Invalid;
        }

        var suggestionId = input.SuggestionId ?? (await taste.GetSuggestionAsync(itemId, ct))?.Id;
        if (input.SuggestionId is not null && (await taste.GetSuggestionByIdAsync(input.SuggestionId, ct))?.ItemId != itemId)
        {
            return RateOutcome.Invalid;
        }

        var now = time.GetUtcNow();
        var rating = await taste.GetRatingAsync(itemId, ct);
        var isNew = rating is null;
        rating ??= Rating.Create(ids.NewId(), itemId, input.Verdict, suggestionId, now);
        rating.Rate(input.Verdict, suggestionId, now);
        rating.Explain(input.Reasons, input.Words);
        await taste.SaveRatingAsync(rating, isNew, ct);
        if (input.Watched is { } watched)
        {
            await items.SetWatchedAsync(itemId, watched ? now : null, ct, evenIfRemoved: true);
        }

        Announce(item);
        return RateOutcome.Rated;
    }
}
