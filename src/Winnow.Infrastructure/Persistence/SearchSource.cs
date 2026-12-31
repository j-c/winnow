using Microsoft.EntityFrameworkCore;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;

namespace Winnow.Infrastructure.Persistence;

public sealed class SearchSource(IDbContextFactory<WinnowDbContext> factory) : ISearchSource
{
    /// <summary>So that no question to the database gets too long. Many small ones are slower than a few of this size.</summary>
    private const int AtOnce = 500;

    public async Task<IReadOnlyList<ItemState>> GetStatesAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Items
            .Select(i => new ItemState(i.Id, i.Status, i.UpdatedAt, db.Gists.Any(g => g.ItemId == i.Id && g.Additions != null)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Verdict>> GetVerdictsAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var verdicts = new Dictionary<string, Verdict>(StringComparer.Ordinal);
        foreach (var suggested in await db.Suggestions.Where(s => !s.OfEarlierGist).OrderBy(s => s.Id).Select(s => new { s.ItemId, s.Verdict }).ToListAsync(cancellationToken))
        {
            verdicts[suggested.ItemId] = suggested.Verdict; // the newest is the last
        }

        foreach (var rated in await db.Ratings.Select(r => new { r.ItemId, r.Verdict }).ToListAsync(cancellationToken))
        {
            verdicts[rated.ItemId] = rated.Verdict;
        }

        return verdicts;
    }

    public async Task<IReadOnlyList<ItemTexts>> ReadAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        List<ItemTexts> read = [];
        foreach (var some in ids.Chunk(AtOnce).Select(c => c.ToList()))
        {
            var points = (await db.KeyPoints.Where(k => some.Contains(k.GistItemId)).OrderBy(k => k.Ordinal)
                .Select(k => new { k.GistItemId, k.Text, k.Quote }).ToListAsync(cancellationToken)).ToLookup(k => k.GistItemId, k => new KeyPointTexts(k.Text, k.Quote));
            var tags = (await db.GistTags.Where(t => some.Contains(t.GistItemId)).OrderBy(t => t.Ordinal)
                .Select(t => new { t.GistItemId, t.Name, t.Key }).ToListAsync(cancellationToken)).ToLookup(t => t.GistItemId, t => new TagText(t.Name, t.Key));
            var gists = (await db.Gists.Where(g => some.Contains(g.ItemId))
                .Select(g => new { g.ItemId, g.Tldr, g.Additions }).ToListAsync(cancellationToken))
                .ToDictionary(g => g.ItemId, g => new GistTexts(g.Tldr, [.. points[g.ItemId]], g.Additions, [.. tags[g.ItemId]]));
            var items = await db.Items.Where(i => some.Contains(i.Id)).Select(i => new { i.Id, i.Title, i.ChannelName }).ToListAsync(cancellationToken);
            read.AddRange(items.Select(i => new ItemTexts(i.Id, i.Title, i.ChannelName, gists.GetValueOrDefault(i.Id))));
        }

        return read;
    }
}
