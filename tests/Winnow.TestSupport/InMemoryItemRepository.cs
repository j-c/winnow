using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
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

    public Task<IReadOnlyList<Item>> ListUnfinishedAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IReadOnlyList<Item> list = [.. _items.Values.Where(i => i.Status is ItemStatus.Queued or ItemStatus.FetchingCaptions or ItemStatus.Summarising)];
            return Task.FromResult(list);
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
}
