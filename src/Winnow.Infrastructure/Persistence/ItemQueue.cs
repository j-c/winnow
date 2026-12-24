using Microsoft.EntityFrameworkCore;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;

namespace Winnow.Infrastructure.Persistence;

/// <summary>
/// The item table as a durable queue (research R6). A claim is a compare-and-swap on the item's
/// status and update time, so exactly one worker wins each item on any provider, with no raw SQL.
/// </summary>
public sealed class ItemQueue(IDbContextFactory<WinnowDbContext> factory, TimeProvider clock) : IItemQueue
{
    private const int MaxClaimAttempts = 5;

    public async Task<Item?> ClaimNextAsync(string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxClaimAttempts; attempt++)
        {
            var now = clock.GetUtcNow();
            await using var db = await factory.CreateDbContextAsync(cancellationToken);

            var candidate = await db.Items.AsNoTracking()
                .Where(i => (i.Status == ItemStatus.Queued && (i.NextAttemptAt == null || i.NextAttemptAt <= now))
                    || ((i.Status == ItemStatus.FetchingCaptions || i.Status == ItemStatus.Summarising)
                        && i.LeaseExpiresAt != null && i.LeaseExpiresAt <= now))
                .OrderBy(i => i.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (candidate is null)
            {
                return null;
            }

            // Everything the claim decision rested on. Status and update time alone are not enough: an item can go
            // Queued -> in progress -> Queued (an automatic retry) between our read and our write, and look unchanged.
            var priorStatus = candidate.Status;
            var priorUpdatedAt = candidate.UpdatedAt;
            var priorAttempts = candidate.Attempts;
            var priorNextAttemptAt = candidate.NextAttemptAt;
            var priorLeaseExpiresAt = candidate.LeaseExpiresAt;
            candidate.Claim(workerId, now + leaseDuration, now);

            var status = candidate.Status;
            var owner = candidate.LeaseOwner;
            var expires = candidate.LeaseExpiresAt;
            var updatedAt = candidate.UpdatedAt;
            var won = await db.Items
                .Where(i => i.Id == candidate.Id && i.Status == priorStatus && i.UpdatedAt == priorUpdatedAt
                    && i.Attempts == priorAttempts && i.NextAttemptAt == priorNextAttemptAt && i.LeaseExpiresAt == priorLeaseExpiresAt)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(i => i.Status, status)
                        .SetProperty(i => i.LeaseOwner, owner)
                        .SetProperty(i => i.LeaseExpiresAt, expires)
                        .SetProperty(i => i.NextAttemptAt, (DateTimeOffset?)null)
                        .SetProperty(i => i.UpdatedAt, updatedAt),
                    cancellationToken);
            if (won == 1)
            {
                return candidate;
            }

            // Someone else changed the item first: look for the next candidate.
        }

        return null;
    }

    public async Task<Item?> ClaimNextSuggestionAsync(string workerId, TimeSpan leaseDuration, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxClaimAttempts; attempt++)
        {
            var now = clock.GetUtcNow();
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var candidate = await db.Items.AsNoTracking()
                .Where(i => i.Status == ItemStatus.Done && i.SuggestionState == SuggestionState.Pending
                    && (i.LeaseExpiresAt == null || i.LeaseExpiresAt <= now))
                .OrderBy(i => i.UpdatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (candidate is null)
            {
                return null;
            }

            var priorUpdatedAt = candidate.UpdatedAt;
            var priorLeaseExpiresAt = candidate.LeaseExpiresAt;
            candidate.ClaimSuggestion(workerId, now + leaseDuration, now);

            var expires = candidate.LeaseExpiresAt;
            var won = await db.Items
                .Where(i => i.Id == candidate.Id && i.Status == ItemStatus.Done && i.SuggestionState == SuggestionState.Pending
                    && i.UpdatedAt == priorUpdatedAt && i.LeaseExpiresAt == priorLeaseExpiresAt)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(i => i.LeaseOwner, workerId)
                        .SetProperty(i => i.LeaseExpiresAt, expires)
                        .SetProperty(i => i.UpdatedAt, now),
                    cancellationToken);
            if (won == 1)
            {
                return candidate;
            }
        }

        return null;
    }

    public async Task<DateTimeOffset?> GetNextDueAtAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        var backoff = await db.Items.AsNoTracking()
            .Where(i => i.Status == ItemStatus.Queued && i.NextAttemptAt != null && i.NextAttemptAt > now)
            .MinAsync(i => i.NextAttemptAt, cancellationToken);
        var lease = await db.Items.AsNoTracking()
            .Where(i => (i.Status == ItemStatus.FetchingCaptions || i.Status == ItemStatus.Summarising
                    || (i.Status == ItemStatus.Done && i.SuggestionState == SuggestionState.Pending))
                && i.LeaseExpiresAt != null && i.LeaseExpiresAt > now)
            .MinAsync(i => i.LeaseExpiresAt, cancellationToken);

        return (backoff, lease) switch
        {
            (null, null) => null,
            (null, var l) => l,
            (var b, null) => b,
            var (b, l) => b < l ? b : l,
        };
    }

    public async Task<bool> RenewLeaseAsync(string itemId, string workerId, DateTimeOffset leaseExpiresAt, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var renewed = await db.Items
            .Where(i => i.Id == itemId && i.LeaseOwner == workerId
                && (i.Status == ItemStatus.FetchingCaptions || i.Status == ItemStatus.Summarising
                    || (i.Status == ItemStatus.Done && i.SuggestionState == SuggestionState.Pending)))
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.LeaseExpiresAt, leaseExpiresAt), cancellationToken);
        return renewed == 1;
    }

    public async Task<IReadOnlyList<string>> RecoverInterruptedAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Items
            .Where(i => i.Status == ItemStatus.Done && i.SuggestionState == SuggestionState.Pending && i.LeaseOwner != null)
            .ExecuteUpdateAsync(
                set => set.SetProperty(i => i.LeaseOwner, (string?)null).SetProperty(i => i.LeaseExpiresAt, (DateTimeOffset?)null), cancellationToken);
        var ids = await db.Items.AsNoTracking()
            .Where(i => i.Status == ItemStatus.FetchingCaptions || i.Status == ItemStatus.Summarising)
            .Select(i => i.Id)
            .ToListAsync(cancellationToken);
        if (ids.Count == 0)
        {
            return [];
        }

        await db.Items
            .Where(i => ids.Contains(i.Id) && (i.Status == ItemStatus.FetchingCaptions || i.Status == ItemStatus.Summarising))
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(i => i.Status, ItemStatus.Queued)
                    .SetProperty(i => i.LeaseOwner, (string?)null)
                    .SetProperty(i => i.LeaseExpiresAt, (DateTimeOffset?)null)
                    .SetProperty(i => i.NextAttemptAt, (DateTimeOffset?)null)
                    .SetProperty(i => i.UpdatedAt, now),
                cancellationToken);
        return ids;
    }
}
