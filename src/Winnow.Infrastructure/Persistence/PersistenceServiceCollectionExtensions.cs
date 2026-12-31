using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Core.Ids;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Persistence.Postgres;
using Winnow.Infrastructure.Persistence.Sqlite;

namespace Winnow.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the database chosen by <c>Database:Provider</c> (SQLite by default, or PostgreSQL),
    /// the repository, queue and usage recorder. Call <see cref="InitializeDatabaseAsync"/> at startup.
    /// </summary>
    public static IServiceCollection AddWinnowPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<WinnowOptions>().Bind(configuration.GetSection(WinnowOptions.SectionName)).ValidateOnStart();
        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<WinnowOptions>, WinnowOptionsValidator>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>());
        services.TryAddSingleton(sp => sp.GetRequiredService<IOptions<WinnowOptions>>().Value);
        services.TryAddSingleton(sp => sp.GetRequiredService<IOptions<DatabaseOptions>>().Value);
        services.TryAddSingleton(TimeProvider.System);

        // The provider is chosen when the factory is first resolved, not while services are registered,
        // so configuration supplied late (secrets, test overrides) is always honoured.
        services.AddSingleton<IDbContextFactory<WinnowDbContext>>(sp =>
        {
            var database = sp.GetRequiredService<DatabaseOptions>();
            if (database.IsPostgres)
            {
                var options = new DbContextOptionsBuilder<PostgresWinnowDbContext>().UseNpgsql(database.ConnectionString).Options;
                return new DbContextFactoryAdapter<PostgresWinnowDbContext>(new PooledDbContextFactory<PostgresWinnowDbContext>(options));
            }

            var path = Path.Combine(sp.GetRequiredService<WinnowOptions>().DataDirectory, "winnow.db");
            var sqlite = new DbContextOptionsBuilder<SqliteWinnowDbContext>().UseSqlite($"Data Source={path}").Options;
            return new DbContextFactoryAdapter<SqliteWinnowDbContext>(new PooledDbContextFactory<SqliteWinnowDbContext>(sqlite));
        });

        services.TryAddSingleton<IIdGenerator, UlidGenerator>();
        services.TryAddSingleton<IItemRepository, ItemRepository>();
        services.TryAddSingleton<ISearchSource, SearchSource>();
        services.TryAddSingleton<ITasteRepository, TasteRepository>();
        services.TryAddSingleton<ITasteCheckRepository, TasteCheckRepository>();
        services.TryAddSingleton<IItemQueue, ItemQueue>();
        services.TryAddSingleton<ILlmCallRecorder, LlmCallRecorder>();
        services.TryAddSingleton<IDatabaseHealth, DatabaseHealth>();
        services.TryAddSingleton<DatabaseInitializer>();
        return services;
    }

    /// <summary>Creates the SQLite directory if needed, applies migrations and sets the journal mode.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var database = services.GetRequiredService<DatabaseOptions>();
        if (!database.IsPostgres)
        {
            Directory.CreateDirectory(services.GetRequiredService<WinnowOptions>().DataDirectory);
        }

        await services.GetRequiredService<DatabaseInitializer>().InitializeAsync(cancellationToken);
    }
}
