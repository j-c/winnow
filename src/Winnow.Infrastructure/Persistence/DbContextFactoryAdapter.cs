using Microsoft.EntityFrameworkCore;

namespace Winnow.Infrastructure.Persistence;

/// <summary>Lets the provider-specific context factory be injected as the provider-neutral one.</summary>
internal sealed class DbContextFactoryAdapter<TContext>(IDbContextFactory<TContext> inner) : IDbContextFactory<WinnowDbContext>
    where TContext : WinnowDbContext
{
    public WinnowDbContext CreateDbContext() => inner.CreateDbContext();

    public async Task<WinnowDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        await inner.CreateDbContextAsync(cancellationToken);
}
