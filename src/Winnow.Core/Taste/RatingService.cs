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
/// ignores never does.
/// </summary>
public sealed class RatingService(IItemRepository items, ITasteRepository taste, IIdGenerator ids, TimeProvider time)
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

        return await SaveAsync(itemId, input, cancellationToken);
    }

    public async Task<bool> RemoveAsync(string itemId, CancellationToken cancellationToken) =>
        await items.GetAsync(itemId, cancellationToken) is not null && await taste.DeleteRatingAsync(itemId, cancellationToken);

    /// <summary>The owner opened the source from Winnow, or says whether they have seen it. Never a rating by itself (FR-005, FR-007).</summary>
    public Task<bool> SetWatchedAsync(string itemId, bool watched, CancellationToken cancellationToken) =>
        items.SetWatchedAsync(itemId, watched ? time.GetUtcNow() : null, cancellationToken);

    /// <summary>Corrects a rating from the list of ratings, also when its gist was deleted (FR-026).</summary>
    public async Task<RateOutcome> CorrectAsync(string ratingId, RatingInput input, CancellationToken cancellationToken) =>
        (await taste.ListRatedAsync([ratingId], cancellationToken)).SingleOrDefault() is { } rated
            ? await SaveAsync(rated.Item.Id, input with { SuggestionId = input.SuggestionId ?? rated.Rating.SuggestionId }, cancellationToken)
            : RateOutcome.NotFound;

    private async Task<RateOutcome> SaveAsync(string itemId, RatingInput input, CancellationToken ct)
    {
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

        return RateOutcome.Rated;
    }
}
