using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Winnow.Core.Gists;
using Winnow.Core.Transcripts;

namespace Winnow.Infrastructure.Persistence.Postgres;

public sealed class PostgresWinnowDbContext(DbContextOptions<PostgresWinnowDbContext> options) : WinnowDbContext(options)
{
    protected override void ConfigureProviderModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Transcript>().Property(t => t.Segments).HasColumnType("jsonb");
        modelBuilder.Entity<Gist>().Property(g => g.UncoveredRanges).HasColumnType("jsonb");
    }
}

/// <summary>Used only by <c>dotnet ef</c> to generate migrations; never connects.</summary>
internal sealed class PostgresDesignTimeFactory : IDesignTimeDbContextFactory<PostgresWinnowDbContext>
{
    public PostgresWinnowDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PostgresWinnowDbContext>().UseNpgsql("Host=localhost;Database=design-time").Options);
}
