using Microsoft.EntityFrameworkCore;
using Winnow.Core.Abstractions;

namespace Winnow.Infrastructure.Persistence;

public sealed class DatabaseHealth(IDbContextFactory<WinnowDbContext> factory) : IDatabaseHealth
{
    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken)
    {
        try
        {
            // A real query: proves the database is reachable and the schema has been created.
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            await db.Items.AsNoTracking().Select(i => i.Id).Take(1).ToListAsync(cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }
}
