using Microsoft.EntityFrameworkCore;
using Winnow.Infrastructure.Persistence;
using Winnow.Infrastructure.Persistence.Postgres;
using Winnow.Infrastructure.Persistence.Sqlite;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>The factories <c>dotnet ef</c> uses to make migrations build a model without connecting to anything.</summary>
public sealed class DesignTimeFactoryTests
{
    [Fact]
    public void The_sqlite_design_time_factory_builds_the_model()
    {
        using var context = new SqliteDesignTimeFactory().CreateDbContext([]);

        Assert.NotNull(context.Model.FindEntityType(typeof(Core.Items.Item)));
    }

    [Fact]
    public void The_postgres_design_time_factory_builds_the_model_with_json_columns()
    {
        using var context = new PostgresDesignTimeFactory().CreateDbContext([]);

        var segments = context.Model.FindEntityType(typeof(Core.Transcripts.Transcript))!.FindProperty(nameof(Core.Transcripts.Transcript.Segments))!;
        Assert.Equal("jsonb", segments.GetColumnType());
    }

    [Fact]
    public async Task The_provider_neutral_factory_can_create_a_context_synchronously_too()
    {
        await using var db = await PersistenceHarness.CreateSqliteAsync("wal");
        IDbContextFactory<WinnowDbContext> adapter = new DbContextFactoryAdapter<SqliteWinnowDbContext>(
            new DelegateFactory<SqliteWinnowDbContext>(() => (SqliteWinnowDbContext)db.Factory.CreateDbContext()));

        using var context = adapter.CreateDbContext();

        Assert.NotNull(context);
    }

    private sealed class DelegateFactory<TContext>(Func<TContext> create) : IDbContextFactory<TContext>
        where TContext : DbContext
    {
        public TContext CreateDbContext() => create();
    }
}
