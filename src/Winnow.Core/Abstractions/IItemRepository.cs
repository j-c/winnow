using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Abstractions;

/// <summary>
/// Items and what belongs to them. Whatever changes a title, a channel, a finished gist or its tags has to change <see cref="Item.UpdatedAt"/>
/// in the same step: the search reads an item again only then (<see cref="ISearchSource"/>).
/// </summary>
public interface IItemRepository
{
    Task AddAsync(Item item, CancellationToken cancellationToken);

    Task<Item?> GetAsync(string id, CancellationToken cancellationToken);

    /// <summary>These items, newest first. One that is gone is missing.</summary>
    Task<IReadOnlyList<Item>> GetAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken);

    Task<Item?> GetByVideoIdAsync(string videoId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the item's current state, apart from its watched mark, its removal and its reprocessing, which have methods of their own: a
    /// worker that holds an older copy must not undo them. Throws if the item no longer exists.
    /// </summary>
    Task UpdateAsync(Item item, CancellationToken cancellationToken);

    /// <summary>Newest first (by ID). <paramref name="beforeId"/> is the last ID of the previous page.</summary>
    Task<IReadOnlyList<Item>> ListNewestFirstAsync(string? beforeId, int limit, CancellationToken cancellationToken);

    /// <summary>Sets or clears the watched mark (003 FR-005); a mark that is there keeps its time. Returns false if there is no such item.</summary>
    /// <param name="evenIfRemoved">Also for a deleted item whose rating was kept: only the taste page does this.</param>
    Task<bool> SetWatchedAsync(string id, DateTimeOffset? at, CancellationToken cancellationToken, bool evenIfRemoved = false);

    /// <summary>Deletes the item with everything that belongs to it. Returns false if it did not exist.</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken);

    /// <summary>Saves or replaces the transcript for its item.</summary>
    Task SaveTranscriptAsync(Transcript transcript, CancellationToken cancellationToken);

    Task<Transcript?> GetTranscriptAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>Saves or replaces the gist (with its key points and tags) for its item.</summary>
    Task SaveGistAsync(Gist gist, CancellationToken cancellationToken);

    /// <summary>Stores the tags of a gist that is stored already, in place of the ones it has. Changes nothing else.</summary>
    Task SaveTagsAsync(Gist gist, CancellationToken cancellationToken);

    /// <summary>The tags of all gists but that of <paramref name="exceptItemId"/>, each spelling with the number of gists that have it.</summary>
    Task<LibraryTags> GetLibraryTagsAsync(string exceptItemId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the additions that <see cref="Gist.AddAdditions"/> gave to an older gist. Changes nothing else, and nothing at all when the
    /// stored gist has some by now.
    /// </summary>
    Task SaveAdditionsAsync(Gist gist, CancellationToken cancellationToken);

    Task<Gist?> GetGistAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores that the gist of a finished item is to be made again (<see cref="Item.RequestReprocessing"/>). Changes nothing else, so a worker
    /// that makes a suggestion for it goes on. Returns false when the item is gone or it was asked for already.
    /// </summary>
    Task<bool> RequestReprocessingAsync(Item item, CancellationToken cancellationToken);

    /// <summary>
    /// Stores that a reprocessing failed or waits for its next try, and ends the lease. Returns false, and changes nothing, when
    /// <paramref name="worker"/> does not hold it any more or the item is gone.
    /// </summary>
    Task<bool> SaveReprocessingAsync(Item item, string worker, CancellationToken cancellationToken);

    /// <summary>
    /// Puts a new gist with its key points and tags, and a new suggestion, in place of the old ones, and ends the reprocessing: all of it or
    /// nothing. Earlier suggestions stay for the ratings that answer them. Returns false as <see cref="SaveReprocessingAsync"/> does.
    /// </summary>
    Task<bool> ReplaceGistAsync(Item item, string worker, Gist gist, Suggestion suggestion, CancellationToken cancellationToken);
}
