using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.Web.Api;

/// <summary>An item with everything that is shown of it.</summary>
public sealed record ItemView(Item Item, Gist? Gist = null, Transcript? Transcript = null, Suggestion? Suggestion = null, Rating? Rating = null, SuggestionBasis? Basis = null);

/// <summary>Reads an item with what is shown of it: the gist, its suggestion and the transcript once it is done.</summary>
public sealed class ItemViewLoader(IItemRepository items, ITasteRepository taste, TasteDescriptionService description)
{
    /// <summary>A reprocessing changes an item when it is claimed and when it ends, so more than this is never needed.</summary>
    private const int MaxReads = 5;

    public async Task<ItemView?> LoadAsync(string id, CancellationToken cancellationToken)
    {
        var item = await items.GetAsync(id, cancellationToken);
        return item is null ? null : await LoadAsync(item, cancellationToken);
    }

    /// <summary>
    /// Its parts are read one after the other, and a gist can be replaced meanwhile. Then all of them are read again, so that nobody gets the
    /// key points of one gist with the suggestion of the other (005 FR-022).
    /// </summary>
    public async Task<ItemView> LoadAsync(Item item, CancellationToken cancellationToken)
    {
        for (var read = 1; ; read++)
        {
            var view = await ReadAsync(item, cancellationToken);
            if (read == MaxReads || item.Status != ItemStatus.Done || await items.GetAsync(item.Id, cancellationToken) is not { } now || now.UpdatedAt == item.UpdatedAt)
            {
                return view;
            }

            item = now;
        }
    }

    private async Task<ItemView> ReadAsync(Item item, CancellationToken cancellationToken)
    {
        if (item.Status != ItemStatus.Done)
        {
            return new ItemView(item);
        }

        var gist = await items.GetGistAsync(item.Id, cancellationToken);
        var transcript = await items.GetTranscriptAsync(item.Id, cancellationToken);
        var suggestion = await taste.GetSuggestionAsync(item.Id, cancellationToken);
        var basis = suggestion is null ? null : await SuggestionBasis.OfAsync(suggestion, taste, description, cancellationToken);
        return new ItemView(item, gist, transcript, suggestion, await taste.GetRatingAsync(item.Id, cancellationToken), basis);
    }

    /// <summary>What library rows need: the suggestions and ratings, read for all of them at once, but neither gist nor transcript.</summary>
    public async Task<IReadOnlyList<ItemView>> LoadRowsAsync(IReadOnlyList<Item> page, CancellationToken cancellationToken)
    {
        string[] done = [.. page.Where(i => i.Status == ItemStatus.Done).Select(i => i.Id)];
        var suggestions = await taste.GetSuggestionsAsync(done, cancellationToken);
        var ratings = await taste.GetRatingsAsync(done, cancellationToken);
        return [.. page.Select(item => new ItemView(item, Suggestion: suggestions.GetValueOrDefault(item.Id), Rating: ratings.GetValueOrDefault(item.Id)))];
    }
}
