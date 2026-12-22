using Winnow.Core.Taste;

namespace Winnow.Core.Abstractions;

/// <summary>What Winnow suggested, and what it was based on (spec 003).</summary>
public interface ITasteRepository
{
    /// <summary>Stores a suggestion together with the description it was made with, which is kept once for each text.</summary>
    Task AddSuggestionAsync(Suggestion suggestion, TasteText taste, CancellationToken cancellationToken);

    /// <summary>The suggestion to show for an item; null when it has none.</summary>
    Task<Suggestion?> GetSuggestionAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>The same for a page of items at once, by item. Items without a suggestion are missing.</summary>
    Task<IReadOnlyDictionary<string, Suggestion>> GetSuggestionsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken);

    /// <summary>A description that suggestions were made with; null when it was never used or has been deleted.</summary>
    Task<TasteText?> GetTasteTextAsync(string hash, CancellationToken cancellationToken);
}
