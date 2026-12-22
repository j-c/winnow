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

    public Task<Suggestion?> GetSuggestionAsync(string itemId, CancellationToken cancellationToken) =>
        Task.FromResult(Suggestion.Current(_suggestions.Where(s => s.ItemId == itemId)));

    public Task<IReadOnlyDictionary<string, Suggestion>> GetSuggestionsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, Suggestion>>(
            _suggestions.Where(s => itemIds.Contains(s.ItemId)).GroupBy(s => s.ItemId).Select(Suggestion.Current).OfType<Suggestion>().ToDictionary(s => s.ItemId));

    public Task<TasteText?> GetTasteTextAsync(string hash, CancellationToken cancellationToken) => Task.FromResult(_texts.GetValueOrDefault(hash));
}
