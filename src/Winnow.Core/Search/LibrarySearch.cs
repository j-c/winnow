using Winnow.Core.Abstractions;
using Winnow.Core.Gists;

namespace Winnow.Core.Search;

/// <summary>
/// Searches the library. Before each search it asks for the state of all items and reads again what differs, so nobody has to tell it about a
/// change (specs/009-library-search/research.md, R2). What is searched for is not logged and not kept (009 FR-022).
/// </summary>
public sealed class LibrarySearch(ISearchSource source)
{
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private LibraryIndex _index = LibraryIndex.Empty;

    public async Task<Found> FindAsync(Filter filter, CancellationToken cancellationToken)
    {
        var index = await UpToDateAsync(cancellationToken);
        return index.Find(filter, await VerdictsForAsync(filter, cancellationToken));
    }

    /// <summary>The tags of what <see cref="FindAsync"/> finds. With words, only those that they fit.</summary>
    /// <param name="withSimilar">Counts the similar ones as well.</param>
    public async Task<OfferedTags> OfferTagsAsync(Filter filter, IReadOnlyList<TypedWord> like, bool withSimilar, CancellationToken cancellationToken)
    {
        var index = await UpToDateAsync(cancellationToken);
        return index.Offer(filter, like, withSimilar, await VerdictsForAsync(filter, cancellationToken));
    }

    /// <summary>For the items of one page, why each was found. Only those are there whose row does not show it.</summary>
    /// <param name="items">Their IDs, and whether they are finished.</param>
    public async Task<IReadOnlyDictionary<string, Excerpt>> ExplainAsync(IReadOnlyDictionary<string, bool> items, IReadOnlyList<TypedWord> words, CancellationToken cancellationToken)
    {
        if (items.Count == 0 || words.Count == 0)
        {
            return new Dictionary<string, Excerpt>();
        }

        var texts = await source.ReadAsync([.. items.Keys], cancellationToken);
        return texts.Select(t => (t.Id, Why: Excerpt.Of(t, items[t.Id], words))).Where(t => t.Why is not null).ToDictionary(t => t.Id, t => t.Why!);
    }

    private async Task<IReadOnlyDictionary<string, Verdict>?> VerdictsForAsync(Filter filter, CancellationToken cancellationToken) =>
        filter.Verdicts.Count == 0 ? null : await source.GetVerdictsAsync(cancellationToken);

    /// <summary>Reads the library before anybody searches. Returns how many items it has.</summary>
    public async Task<int> PrepareAsync(CancellationToken cancellationToken) => (await UpToDateAsync(cancellationToken)).Count;

    private async Task<LibraryIndex> UpToDateAsync(CancellationToken cancellationToken)
    {
        await _oneAtATime.WaitAsync(cancellationToken);
        try
        {
            // Not cancelled with the search that happens to be the first: every letter ends the search before it, and the next would start anew.
            var states = await source.GetStatesAsync(CancellationToken.None);
            var changed = _index.OutOfDate(states);
            if (changed.Count > 0 || states.Count != _index.Count)
            {
                IReadOnlyList<ItemTexts> texts = changed.Count == 0 ? [] : await source.ReadAsync([.. changed.Select(s => s.Id)], CancellationToken.None);
                _index = _index.With(states, texts.ToDictionary(t => t.Id));
            }

            cancellationToken.ThrowIfCancellationRequested();
            return _index;
        }
        finally
        {
            _oneAtATime.Release();
        }
    }
}
