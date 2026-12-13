using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Winnow.Infrastructure.Persistence;

/// <summary>Applies migrations at startup and sets the SQLite journal mode (research R7).</summary>
public sealed partial class DatabaseInitializer(
    IDbContextFactory<WinnowDbContext> factory,
    DatabaseOptions options,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);

        if (!options.IsPostgres)
        {
            var mode = options.SqliteJournalMode.ToLowerInvariant();

            // The mode is validated to be 'wal' or 'delete', so interpolating it is safe; PRAGMA takes no parameters.
#pragma warning disable EF1002
            await db.Database.ExecuteSqlRawAsync($"PRAGMA journal_mode={mode};", cancellationToken);
#pragma warning restore EF1002
            LogSqlite(mode);
        }
        else
        {
            LogPostgres();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database ready: SQLite, journal mode {JournalMode}")]
    private partial void LogSqlite(string journalMode);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database ready: PostgreSQL")]
    private partial void LogPostgres();
}
