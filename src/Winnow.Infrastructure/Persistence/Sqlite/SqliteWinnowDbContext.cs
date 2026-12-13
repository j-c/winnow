using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Winnow.Infrastructure.Persistence.Sqlite;

public sealed class SqliteWinnowDbContext(DbContextOptions<SqliteWinnowDbContext> options) : WinnowDbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        // SQLite cannot compare or order DateTimeOffset values in SQL, so store UTC ticks.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToUtcTicksConverter>();
    }
}

internal sealed class DateTimeOffsetToUtcTicksConverter()
    : ValueConverter<DateTimeOffset, long>(value => value.UtcTicks, ticks => new DateTimeOffset(ticks, TimeSpan.Zero));

/// <summary>Used only by <c>dotnet ef</c> to generate migrations.</summary>
internal sealed class SqliteDesignTimeFactory : IDesignTimeDbContextFactory<SqliteWinnowDbContext>
{
    public SqliteWinnowDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqliteWinnowDbContext>().UseSqlite("Data Source=design-time.db").Options);
}
