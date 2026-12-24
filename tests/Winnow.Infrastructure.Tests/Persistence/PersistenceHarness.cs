using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Winnow.Core.Ids;
using Winnow.Infrastructure.Persistence;
using Winnow.Infrastructure.Persistence.Postgres;
using Winnow.Infrastructure.Persistence.Sqlite;

namespace Winnow.Infrastructure.Tests.Persistence;

internal sealed class TestDbContextFactory<TContext>(DbContextOptions<TContext> options, Func<DbContextOptions<TContext>, TContext> create)
    : IDbContextFactory<WinnowDbContext>
    where TContext : WinnowDbContext
{
    public WinnowDbContext CreateDbContext() => create(options);
}

/// <summary>A freshly migrated database on one provider, plus the services under test.</summary>
public sealed class PersistenceHarness : IAsyncDisposable
{
    private readonly Func<Task> _cleanup;
    private int _videoCounter;

    private PersistenceHarness(IDbContextFactory<WinnowDbContext> factory, DatabaseOptions options, Func<Task> cleanup)
    {
        Factory = factory;
        Options = options;
        _cleanup = cleanup;
        Clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero));
        Ids = new UlidGenerator(Clock);
        Repository = new ItemRepository(factory);
        Taste = new TasteRepository(factory);
        Checks = new TasteCheckRepository(factory);
        Queue = new ItemQueue(factory, Clock);
        Recorder = new LlmCallRecorder(factory, NullLogger<LlmCallRecorder>.Instance);
    }

    public IDbContextFactory<WinnowDbContext> Factory { get; }

    public DatabaseOptions Options { get; }

    public FakeTimeProvider Clock { get; }

    public UlidGenerator Ids { get; }

    public ItemRepository Repository { get; }

    public TasteRepository Taste { get; }

    public TasteCheckRepository Checks { get; }

    public ItemQueue Queue { get; }

    public LlmCallRecorder Recorder { get; }

    public string NextVideoId() => $"vid{Interlocked.Increment(ref _videoCounter):D8}";

    /// <param name="before">Runs on the empty database, before it is migrated to the latest version.</param>
    public static async Task<PersistenceHarness> CreateSqliteAsync(string journalMode, Func<IDbContextFactory<WinnowDbContext>, Task>? before = null)
    {
        var directory = Path.Combine(Path.GetTempPath(), "winnow-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var options = new DbContextOptionsBuilder<SqliteWinnowDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "winnow.db")}")
            .Options;
        var factory = new TestDbContextFactory<SqliteWinnowDbContext>(options, o => new SqliteWinnowDbContext(o));
        var databaseOptions = new DatabaseOptions { Provider = "sqlite", SqliteJournalMode = journalMode };
        await (before?.Invoke(factory) ?? Task.CompletedTask);
        await new DatabaseInitializer(factory, databaseOptions, NullLogger<DatabaseInitializer>.Instance).InitializeAsync();

        return new PersistenceHarness(factory, databaseOptions, () =>
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, recursive: true);
            return Task.CompletedTask;
        });
    }

    public static async Task<PersistenceHarness> CreatePostgresAsync(string connectionString, Func<IDbContextFactory<WinnowDbContext>, Task>? before = null)
    {
        var schema = "winnow_test_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(connectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", admin);
            await create.ExecuteNonQueryAsync();
        }

        var scoped = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = schema }.ConnectionString;
        var options = new DbContextOptionsBuilder<PostgresWinnowDbContext>().UseNpgsql(scoped).Options;
        var factory = new TestDbContextFactory<PostgresWinnowDbContext>(options, o => new PostgresWinnowDbContext(o));
        var databaseOptions = new DatabaseOptions { Provider = "postgres", ConnectionString = scoped };
        await (before?.Invoke(factory) ?? Task.CompletedTask);
        await new DatabaseInitializer(factory, databaseOptions, NullLogger<DatabaseInitializer>.Instance).InitializeAsync();

        return new PersistenceHarness(factory, databaseOptions, async () =>
        {
            NpgsqlConnection.ClearAllPools();
            await using var admin = new NpgsqlConnection(connectionString);
            await admin.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP SCHEMA \"{schema}\" CASCADE", admin);
            await drop.ExecuteNonQueryAsync();
        });
    }

    public async ValueTask DisposeAsync() => await _cleanup();
}
