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

            var priorStatus = candidate.Status;
            var priorUpdatedAt = candidate.UpdatedAt;
            candidate.Claim(workerId, now + leaseDuration, now);

            var status = candidate.Status;
            var owner = candidate.LeaseOwner;
            var expires = candidate.LeaseExpiresAt;
            var updatedAt = candidate.UpdatedAt;
            var won = await db.Items
                .Where(i => i.Id == candidate.Id && i.Status == priorStatus && i.UpdatedAt == priorUpdatedAt)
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

    public async Task<DateTimeOffset?> GetNextDueAtAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        var backoff = await db.Items.AsNoTracking()
            .Where(i => i.Status == ItemStatus.Queued && i.NextAttemptAt != null && i.NextAttemptAt > now)
            .MinAsync(i => i.NextAttemptAt, cancellationToken);
        var lease = await db.Items.AsNoTracking()
            .Where(i => (i.Status == ItemStatus.FetchingCaptions || i.Status == ItemStatus.Summarising)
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
}
