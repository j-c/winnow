using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.TestSupport;

/// <summary>A dictionary-backed <see cref="IItemRepository"/> for tests of logic that does not need a database.</summary>
public sealed class InMemoryItemRepository : IItemRepository
{
    private readonly Dictionary<string, Item> _items = [];
    private readonly Dictionary<string, Transcript> _transcripts = [];
    private readonly Dictionary<string, Gist> _gists = [];
    private readonly Lock _gate = new();

    public Task AddAsync(Item item, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_items.Values.Any(i => i.VideoId == item.VideoId))
            {
                throw new DuplicateItemException(item.VideoId);
            }

            _items[item.Id] = item;
        }

        return Task.CompletedTask;
    }

    public Task<Item?> GetAsync(string id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_items.GetValueOrDefault(id));
        }
    }

    public Task<IReadOnlyList<Item>> GetAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<Item>>([.. _items.Values.Where(i => ids.Contains(i.Id)).OrderByDescending(i => i.Id, StringComparer.Ordinal)]);
        }
    }

    public Task<Item?> GetByVideoIdAsync(string videoId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_items.Values.FirstOrDefault(i => i.VideoId == videoId));
        }
    }

    public Task UpdateAsync(Item item, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_items.ContainsKey(item.Id))
            {
                throw new InvalidOperationException($"Item {item.Id} no longer exists.");
            }

            _items[item.Id] = item;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Item>> ListNewestFirstAsync(string? beforeId, int limit, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IReadOnlyList<Item> page = [.. _items.Values
                .Where(i => beforeId is null || string.CompareOrdinal(i.Id, beforeId) < 0)
                .OrderByDescending(i => i.Id, StringComparer.Ordinal)
                .Take(limit)];
            return Task.FromResult(page);
        }
    }

    /// <summary>When each item was marked as watched. Items here do not carry the mark themselves: only the database writes it.</summary>
    public Dictionary<string, DateTimeOffset?> Watched { get; } = [];

    public Task<bool> SetWatchedAsync(string id, DateTimeOffset? at, CancellationToken cancellationToken, bool evenIfRemoved = false)
    {
        lock (_gate)
        {
            Watched[id] = at;
            return Task.FromResult(_items.ContainsKey(id));
        }
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _transcripts.Remove(id);
            _gists.Remove(id);
            return Task.FromResult(_items.Remove(id));
        }
    }

    public Task SaveTranscriptAsync(Transcript transcript, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _transcripts[transcript.ItemId] = transcript;
        }

        return Task.CompletedTask;
    }

    public Task<Transcript?> GetTranscriptAsync(string itemId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_transcripts.GetValueOrDefault(itemId));
        }
    }

    public Task SaveGistAsync(Gist gist, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _gists[gist.ItemId] = gist;
        }

        return Task.CompletedTask;
    }

    public Task SaveTagsAsync(Gist gist, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            // As for the additions: the stored gist is the same object.
            return _gists.ContainsKey(gist.ItemId) ? Task.CompletedTask : throw new InvalidOperationException($"No gist for item {gist.ItemId}.");
        }
    }

    public Task<LibraryTags> GetLibraryTagsAsync(string exceptItemId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var tags = _gists.Values.Where(g => g.ItemId != exceptItemId).SelectMany(g => g.Tags);
            return Task.FromResult(new LibraryTags(tags.GroupBy(t => (t.Name, t.Key)).Select(g => new TagCount(g.Key.Name, g.Key.Key, g.Count()))));
        }
    }

    public Task SaveAdditionsAsync(Gist gist, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            // The stored gist is the same object, so it has them already.
            return _gists.ContainsKey(gist.ItemId) ? Task.CompletedTask : throw new InvalidOperationException($"No gist for item {gist.ItemId}.");
        }
    }

    public Task<Gist?> GetGistAsync(string itemId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_gists.GetValueOrDefault(itemId));
        }
    }

    /// <summary>
    /// What was put in place of an old gist. Items here are the objects themselves, so who holds the lease cannot be checked any more when the
    /// result arrives: that is tested against real databases (ReplaceGistTests).
    /// </summary>
    public List<(Gist Gist, Suggestion Suggestion)> Replaced { get; } = [];

    public Task<bool> RequestReprocessingAsync(Item item, CancellationToken cancellationToken) => IsThereAsync(item.Id);

    public Task<bool> SaveReprocessingAsync(Item item, string worker, CancellationToken cancellationToken) => IsThereAsync(item.Id);

    public Task<bool> ReplaceGistAsync(Item item, string worker, Gist gist, Suggestion suggestion, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_items.ContainsKey(item.Id))
            {
                return Task.FromResult(false);
            }

            _gists[item.Id] = gist;
            Replaced.Add((gist, suggestion));
            return Task.FromResult(true);
        }
    }

    private Task<bool> IsThereAsync(string id)
    {
        lock (_gate)
        {
            return Task.FromResult(_items.ContainsKey(id));
        }
    }
}
