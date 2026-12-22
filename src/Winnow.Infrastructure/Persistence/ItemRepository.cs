using Microsoft.EntityFrameworkCore;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;

namespace Winnow.Infrastructure.Persistence;

public sealed class ItemRepository(IDbContextFactory<WinnowDbContext> factory) : IItemRepository
{
    public async Task AddAsync(Item item, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Items.Add(item);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (await ExistsForVideoAsync(item.VideoId, cancellationToken))
            {
                // The unique index on VideoId refused it: another submission of the same video won the race.
                throw new DuplicateItemException(item.VideoId);
            }

            throw;
        }
    }

    private async Task<bool> ExistsForVideoAsync(string videoId, CancellationToken cancellationToken)
    {
        await using var other = await factory.CreateDbContextAsync(cancellationToken);
        return await other.Items.AnyAsync(i => i.VideoId == videoId, cancellationToken);
    }

    public async Task<Item?> GetAsync(string id, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Items.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, cancellationToken);
    }

    public async Task<Item?> GetByVideoIdAsync(string videoId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Items.AsNoTracking().SingleOrDefaultAsync(i => i.VideoId == videoId, cancellationToken);
    }

    public async Task UpdateAsync(Item item, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var entry = db.Items.Update(item);
        entry.Property(i => i.WatchedAt).IsModified = false;
        entry.Property(i => i.RemovedAt).IsModified = false;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> SetWatchedAsync(string id, DateTimeOffset? at, CancellationToken cancellationToken, bool evenIfRemoved = false)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var item = (evenIfRemoved ? db.Items.IgnoreQueryFilters() : db.Items).Where(i => i.Id == id);
        return (at is null
            ? await item.ExecuteUpdateAsync(set => set.SetProperty(i => i.WatchedAt, (DateTimeOffset?)null), cancellationToken)
            : await item.ExecuteUpdateAsync(set => set.SetProperty(i => i.WatchedAt, i => i.WatchedAt ?? at), cancellationToken)) > 0;
    }

    public async Task<IReadOnlyList<Item>> ListNewestFirstAsync(string? beforeId, int limit, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Items.AsNoTracking();
        if (beforeId is not null)
        {
            query = query.Where(i => i.Id.CompareTo(beforeId) < 0);
        }

        return await query.OrderByDescending(i => i.Id).Take(limit).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> ListUnfinishedAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Items.AsNoTracking()
            .Where(i => i.Status != ItemStatus.Done && i.Status != ItemStatus.Failed)
            .OrderByDescending(i => i.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Items.Where(i => i.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public async Task SaveTranscriptAsync(Transcript transcript, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (await db.Transcripts.AnyAsync(t => t.ItemId == transcript.ItemId, cancellationToken))
        {
            db.Transcripts.Update(transcript);
        }
        else
        {
            db.Transcripts.Add(transcript);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Transcript?> GetTranscriptAsync(string itemId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Transcripts.AsNoTracking().SingleOrDefaultAsync(t => t.ItemId == itemId, cancellationToken);
    }

    public async Task SaveGistAsync(Gist gist, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Gists.Where(g => g.ItemId == gist.ItemId).ExecuteDeleteAsync(cancellationToken);
        db.Gists.Add(gist);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveAdditionsAsync(Gist gist, CancellationToken cancellationToken)
    {
        var additions = gist.Additions;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Gists.Where(g => g.ItemId == gist.ItemId && g.Additions == null)
            .ExecuteUpdateAsync(set => set.SetProperty(g => g.Additions, additions), cancellationToken);
    }

    public async Task<Gist?> GetGistAsync(string itemId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Gists.AsNoTracking()
            .Include(g => g.KeyPoints.OrderBy(k => k.Ordinal))
            .SingleOrDefaultAsync(g => g.ItemId == itemId, cancellationToken);
    }
}
