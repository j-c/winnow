using Microsoft.EntityFrameworkCore;
using Winnow.Core.Abstractions;
using Winnow.Core.Taste;

namespace Winnow.Infrastructure.Persistence;

public sealed class TasteCheckRepository(IDbContextFactory<WinnowDbContext> factory) : ITasteCheckRepository
{
    public async Task AddAsync(TasteCheck check, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.TasteChecks.Where(c => c.State != TasteCheckState.Finished).ExecuteDeleteAsync(cancellationToken);
        db.TasteChecks.Add(check);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TasteCheck>> ListAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.TasteChecks.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CheckResult>> GetResultsAsync(string checkId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.CheckResults.AsNoTracking()
            .Where(r => r.CheckId == checkId)
            .Join(db.Ratings, r => r.RatingId, r => r.Id, (result, rating) => new { result, rating.RatedAt, rating.Id })
            .OrderByDescending(r => r.RatedAt).ThenByDescending(r => r.Id)
            .Select(r => r.result)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> AddResultAsync(string checkId, CheckResult? result, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (await db.TasteChecks.Where(c => c.Id == checkId).ExecuteUpdateAsync(set => set.SetProperty(c => c.Done, c => c.Done + 1), cancellationToken) == 0)
        {
            return false;
        }

        if (result is not null && await db.Ratings.AnyAsync(r => r.Id == result.RatingId, cancellationToken))
        {
            db.CheckResults.Add(result);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException) when (!db.Ratings.Any(r => r.Id == result.RatingId))
            {
                // Removed at this very moment: a result goes away with its rating.
            }
        }

        return true;
    }

    public async Task EndAsync(string checkId, TasteCheckState state, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.TasteChecks.SingleOrDefaultAsync(c => c.Id == checkId, cancellationToken) is not { } check)
        {
            return;
        }

        var calls = db.LlmCalls.Where(c => c.CheckId == checkId);
        check.End(state, await calls.SumAsync(c => c.InputTokens ?? 0, cancellationToken), await calls.SumAsync(c => c.OutputTokens ?? 0, cancellationToken), now);
        await db.SaveChangesAsync(cancellationToken);
        if (state == TasteCheckState.Finished)
        {
            await db.TasteChecks.Where(c => c.Id != checkId).ExecuteDeleteAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task InterruptRunningAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var check in (await ListAsync(cancellationToken)).Where(c => c.State == TasteCheckState.Running))
        {
            await EndAsync(check.Id, TasteCheckState.Interrupted, now, cancellationToken);
        }
    }
}
