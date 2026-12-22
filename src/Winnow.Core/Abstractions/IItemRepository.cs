using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Abstractions;

public interface IItemRepository
{
    Task AddAsync(Item item, CancellationToken cancellationToken);

    Task<Item?> GetAsync(string id, CancellationToken cancellationToken);

    Task<Item?> GetByVideoIdAsync(string videoId, CancellationToken cancellationToken);

    /// <summary>Saves the item's current state. Throws if the item no longer exists.</summary>
    Task UpdateAsync(Item item, CancellationToken cancellationToken);

    /// <summary>Newest first (by ID). <paramref name="beforeId"/> is the last ID of the previous page.</summary>
    Task<IReadOnlyList<Item>> ListNewestFirstAsync(string? beforeId, int limit, CancellationToken cancellationToken);

    /// <summary>Items that are queued or in progress, for resync when a client (re)connects.</summary>
    Task<IReadOnlyList<Item>> ListUnfinishedAsync(CancellationToken cancellationToken);

    /// <summary>Deletes the item with its transcript and gist. Returns false if it did not exist.</summary>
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
