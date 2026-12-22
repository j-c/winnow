using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Abstractions;

public interface IItemRepository
{
    Task AddAsync(Item item, CancellationToken cancellationToken);

    Task<Item?> GetAsync(string id, CancellationToken cancellationToken);

    Task<Item?> GetByVideoIdAsync(string videoId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the item's current state, apart from its watched mark and removal, which have methods of their own: a worker that holds an
    /// older copy must not undo them. Throws if the item no longer exists.
    /// </summary>
    Task UpdateAsync(Item item, CancellationToken cancellationToken);

    /// <summary>Newest first (by ID). <paramref name="beforeId"/> is the last ID of the previous page.</summary>
    Task<IReadOnlyList<Item>> ListNewestFirstAsync(string? beforeId, int limit, CancellationToken cancellationToken);

    /// <summary>Items that are queued or in progress, for resync when a client (re)connects.</summary>
    Task<IReadOnlyList<Item>> ListUnfinishedAsync(CancellationToken cancellationToken);

    /// <summary>Sets or clears the watched mark (003 FR-005); a mark that is there keeps its time. Returns false if there is no such item.</summary>
    /// <param name="evenIfRemoved">Also for a deleted item whose rating was kept: only the taste page does this.</param>
    Task<bool> SetWatchedAsync(string id, DateTimeOffset? at, CancellationToken cancellationToken, bool evenIfRemoved = false);

    /// <summary>Deletes the item with everything that belongs to it. Returns false if it did not exist.</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken);

    /// <summary>Saves or replaces the transcript for its item.</summary>
    Task SaveTranscriptAsync(Transcript transcript, CancellationToken cancellationToken);

    Task<Transcript?> GetTranscriptAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>Saves or replaces the gist (and its key points) for its item.</summary>
    Task SaveGistAsync(Gist gist, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the additions that <see cref="Gist.AddAdditions"/> gave to an older gist. Changes nothing else, and nothing at all when the
    /// stored gist has some by now.
    /// </summary>
    Task SaveAdditionsAsync(Gist gist, CancellationToken cancellationToken);

    Task<Gist?> GetGistAsync(string itemId, CancellationToken cancellationToken);
}
