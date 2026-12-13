using Microsoft.EntityFrameworkCore;

namespace Winnow.Infrastructure.Tests.Persistence;

[Trait("Category", "Persistence")]
public class SqliteWalPersistenceTests : PersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("wal");

    [Fact]
    public async Task Journal_mode_is_wal()
    {
        Assert.Equal("wal", await JournalMode(H));
    }

    internal static async Task<string> JournalMode(PersistenceHarness harness)
    {
        await using var db = await harness.Factory.CreateDbContextAsync();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode;";
        return (string)(await command.ExecuteScalarAsync())!;
    }
}

[Trait("Category", "Persistence")]
public class SqliteDeleteJournalPersistenceTests : PersistenceTests
{
    protected override Task<PersistenceHarness> CreateHarnessAsync() => PersistenceHarness.CreateSqliteAsync("delete");

    [Fact]
    public async Task Journal_mode_is_delete_for_network_filesystems()
    {
        Assert.Equal("delete", await SqliteWalPersistenceTests.JournalMode(H));
    }
}

/// <summary>Runs only when WINNOW_TEST_POSTGRES holds a connection string to a disposable server.</summary>
[Trait("Category", "Persistence")]
public class PostgresPersistenceTests : PersistenceTests
{
    private static readonly string? ConnectionString = Environment.GetEnvironmentVariable("WINNOW_TEST_POSTGRES");

    protected override Task<PersistenceHarness> CreateHarnessAsync()
    {
        Assert.SkipWhen(string.IsNullOrWhiteSpace(ConnectionString), "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests.");
        return PersistenceHarness.CreatePostgresAsync(ConnectionString!);
    }
}
