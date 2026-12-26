using Winnow.Core.Taste;

namespace Winnow.Core.Abstractions;

/// <summary>What Winnow suggested, and what it was based on (spec 003).</summary>
public interface ITasteRepository
{
    /// <summary>Stores a suggestion together with the description it was made with, which is kept once for each text.</summary>
    Task AddSuggestionAsync(Suggestion suggestion, TasteText taste, CancellationToken cancellationToken);

    /// <summary>Keeps a description that a suggestion was made with, once for each text. One that the owner has given up meanwhile is not kept.</summary>
    Task KeepTasteTextAsync(TasteText taste, CancellationToken cancellationToken);

    /// <summary>The suggestion to show for an item; null when it has none.</summary>
    Task<Suggestion?> GetSuggestionAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>The same for a page of items at once, by item. Items without a suggestion are missing.</summary>
    Task<IReadOnlyDictionary<string, Suggestion>> GetSuggestionsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken);

    /// <summary>Any stored suggestion, also one that has been replaced or belongs to an earlier gist.</summary>
    Task<Suggestion?> GetSuggestionByIdAsync(string id, CancellationToken cancellationToken);

    Task<Rating?> GetRatingAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>The ratings of a page of items at once, by item. Items that are not rated are missing.</summary>
    Task<IReadOnlyDictionary<string, Rating>> GetRatingsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken);

    Task SaveRatingAsync(Rating rating, bool isNew, CancellationToken cancellationToken);

    /// <summary>Returns false when the item was not rated.</summary>
    Task<bool> DeleteRatingAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a rated item from the library but keeps its rating, with what can calibrate a verdict (003 FR-008). Returns false when the
    /// item does not exist or is not rated; then nothing has changed.
    /// </summary>
    Task<bool> RemoveKeepingRatingAsync(string itemId, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>
    /// Gives a new item the rating that was kept for the same video, with the suggestion it answers and the watched mark, and deletes what
    /// was left of the old one (003 FR-009). Does nothing when none was kept.
    /// </summary>
    Task AdoptKeptRatingAsync(string itemId, string videoId, CancellationToken cancellationToken);

    /// <summary>Ratings with what they were given on, those of deleted gists included, in no particular order.</summary>
    /// <param name="ids">Only these; null for all.</param>
    Task<IReadOnlyList<RatedItem>> ListRatedAsync(IReadOnlyCollection<string>? ids, CancellationToken cancellationToken);

    /// <summary>The IDs of all ratings, newest first.</summary>
    Task<IReadOnlyList<string>> ListRatingIdsAsync(CancellationToken cancellationToken);

    /// <summary>One page of ratings, newest first, those of deleted gists included.</summary>
    Task<IReadOnlyList<RatedItem>> ListRatedPageAsync(RatingCursor? before, int limit, CancellationToken cancellationToken);

    /// <summary>Every suggestion that was made for an item, oldest first.</summary>
    Task<IReadOnlyList<Suggestion>> ListSuggestionsAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets a rating (003 FR-026). When its gist was deleted, everything that was kept for it goes too. Returns false when there is no such
    /// rating.
    /// </summary>
    Task<bool> ForgetRatingAsync(string ratingId, CancellationToken cancellationToken);

    /// <summary>Forgets all ratings, with everything that was kept for them, and the checks made with them. Gists in the library stay.</summary>
    Task ForgetAllRatingsAsync(CancellationToken cancellationToken);

    /// <summary>The owner's description; null while the default is in use.</summary>
    Task<TasteDescription?> GetDescriptionAsync(CancellationToken cancellationToken);

    Task SaveDescriptionAsync(TasteDescription description, CancellationToken cancellationToken);

    /// <summary>Deletes the owner's description and every text of theirs that suggestions were made with.</summary>
    Task DeleteDescriptionAsync(CancellationToken cancellationToken);

    /// <summary>A description that suggestions were made with; null when it was never used or has been deleted.</summary>
    Task<TasteText?> GetTasteTextAsync(string hash, CancellationToken cancellationToken);
}
