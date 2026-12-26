using Winnow.Core.Abstractions;
using Winnow.Core.Taste;

namespace Winnow.TestSupport;

/// <summary>A list-backed <see cref="ITasteRepository"/> for tests of logic that does not need a database.</summary>
public sealed class InMemoryTasteRepository : ITasteRepository
{
    private readonly List<Suggestion> _suggestions = [];
    private readonly Dictionary<string, TasteText> _texts = [];

    public IReadOnlyList<Suggestion> Suggestions => _suggestions;

    /// <summary>Set to make storing fail, as when the database is down or the item is gone.</summary>
    public Exception? Failure { get; set; }

    public Task AddSuggestionAsync(Suggestion suggestion, TasteText taste, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        _suggestions.Add(suggestion);
        _texts.TryAdd(taste.Hash, taste);
        return Task.CompletedTask;
    }

    public Task KeepTasteTextAsync(TasteText taste, CancellationToken cancellationToken)
    {
        _texts.TryAdd(taste.Hash, taste);
        return Task.CompletedTask;
    }

    public Task<Suggestion?> GetSuggestionAsync(string itemId, CancellationToken cancellationToken) =>
        Task.FromResult(Suggestion.Current(_suggestions.Where(s => s.ItemId == itemId)));

    public Task<IReadOnlyDictionary<string, Suggestion>> GetSuggestionsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, Suggestion>>(
            _suggestions.Where(s => itemIds.Contains(s.ItemId)).GroupBy(s => s.ItemId).Select(Suggestion.Current).OfType<Suggestion>().ToDictionary(s => s.ItemId));

    public Dictionary<string, Rating> Ratings { get; } = [];

    /// <summary>Items that were deleted with their rating kept, and videos whose kept rating a new item asked for. What the database does then
    /// is tested against real databases (RatingPersistenceTests).</summary>
    public List<string> Removed { get; } = [];

    public List<(string ItemId, string VideoId)> Adopted { get; } = [];

    public Task<Suggestion?> GetSuggestionByIdAsync(string id, CancellationToken cancellationToken) => Task.FromResult(_suggestions.SingleOrDefault(s => s.Id == id));

    public Task<Rating?> GetRatingAsync(string itemId, CancellationToken cancellationToken) => Task.FromResult(Ratings.GetValueOrDefault(itemId));

    public Task<IReadOnlyDictionary<string, Rating>> GetRatingsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, Rating>>(Ratings.Where(r => itemIds.Contains(r.Key)).ToDictionary());

    public Task SaveRatingAsync(Rating rating, bool isNew, CancellationToken cancellationToken)
    {
        Ratings[rating.ItemId] = rating;
        return Task.CompletedTask;
    }

    public Task<bool> DeleteRatingAsync(string itemId, CancellationToken cancellationToken) => Task.FromResult(Ratings.Remove(itemId));

    public Task<bool> RemoveKeepingRatingAsync(string itemId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var rated = Ratings.ContainsKey(itemId);
        if (rated)
        {
            Removed.Add(itemId);
        }

        return Task.FromResult(rated);
    }

    public Task AdoptKeptRatingAsync(string itemId, string videoId, CancellationToken cancellationToken)
    {
        Adopted.Add((itemId, videoId));
        return Task.CompletedTask;
    }

    /// <summary>What <see cref="ListRatedAsync"/> returns.</summary>
    public List<RatedItem> Rated { get; } = [];

    public TasteDescription? Description { get; private set; }

    public Task<IReadOnlyList<RatedItem>> ListRatedAsync(IReadOnlyCollection<string>? ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RatedItem>>([.. Rated.Where(r => ids is null || ids.Contains(r.Rating.Id))]);

    public Task<IReadOnlyList<string>> ListRatingIdsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([.. Rated.OrderByDescending(r => r.Rating.RatedAt).Select(r => r.Rating.Id)]);

    public Task<IReadOnlyList<RatedItem>> ListRatedPageAsync(RatingCursor? before, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RatedItem>>([.. Rated.OrderByDescending(r => r.Rating.RatedAt).Take(limit)]);

    public Task<IReadOnlyList<Suggestion>> ListSuggestionsAsync(string itemId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Suggestion>>([.. _suggestions.Where(s => s.ItemId == itemId)]);

    public Task<bool> ForgetRatingAsync(string ratingId, CancellationToken cancellationToken) => Task.FromResult(Rated.RemoveAll(r => r.Rating.Id == ratingId) > 0);

    public Task ForgetAllRatingsAsync(CancellationToken cancellationToken)
    {
        Rated.Clear();
        Ratings.Clear();
        return Task.CompletedTask;
    }

    public Task<TasteDescription?> GetDescriptionAsync(CancellationToken cancellationToken) => Task.FromResult(Description);

    public Task SaveDescriptionAsync(TasteDescription description, CancellationToken cancellationToken)
    {
        Description = description;
        return Task.CompletedTask;
    }

    public Task DeleteDescriptionAsync(CancellationToken cancellationToken)
    {
        Description = null;
        return Task.CompletedTask;
    }

    public Task<TasteText?> GetTasteTextAsync(string hash, CancellationToken cancellationToken) => Task.FromResult(_texts.GetValueOrDefault(hash));
}
