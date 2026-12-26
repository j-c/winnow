using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.Infrastructure.Persistence;

/// <summary>
/// The single data model (data-model.md). Provider-specific contexts add only column types and
/// carry their own migrations, because EF Core migrations are provider-specific (research R7).
/// </summary>
public abstract class WinnowDbContext(DbContextOptions options) : DbContext(options)
{
    private const int IdLength = 26;
    private const int HashLength = 64;

    public DbSet<Item> Items => Set<Item>();

    public DbSet<Transcript> Transcripts => Set<Transcript>();

    public DbSet<Gist> Gists => Set<Gist>();

    public DbSet<KeyPoint> KeyPoints => Set<KeyPoint>();

    public DbSet<GistTag> GistTags => Set<GistTag>();

    public DbSet<Suggestion> Suggestions => Set<Suggestion>();

    public DbSet<Rating> Ratings => Set<Rating>();

    public DbSet<TasteDescription> TasteDescriptions => Set<TasteDescription>();

    public DbSet<TasteText> TasteTexts => Set<TasteText>();

    public DbSet<TasteCheck> TasteChecks => Set<TasteCheck>();

    public DbSet<CheckResult> CheckResults => Set<CheckResult>();

    public DbSet<LlmCallRecord> LlmCalls => Set<LlmCallRecord>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<ItemStatus>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<FailureCode>().HaveConversion<string>().HaveMaxLength(40);
        configurationBuilder.Properties<TranscriptKind>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<Verdict>().HaveConversion<string>().HaveMaxLength(16);
        configurationBuilder.Properties<SuggestionState>().HaveConversion<string>().HaveMaxLength(16);
        configurationBuilder.Properties<ReprocessState>().HaveConversion<string>().HaveMaxLength(16);
        configurationBuilder.Properties<TasteCheckState>().HaveConversion<string>().HaveMaxLength(16);
        configurationBuilder.Properties<Completeness>().HaveConversion<string>().HaveMaxLength(16);
        configurationBuilder.Properties<LlmCallOutcome>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Item>(e =>
        {
            e.ToTable("Items");
            e.HasKey(i => i.Id);
            e.Property(i => i.Id).HasMaxLength(IdLength).IsFixedLength();
            e.Property(i => i.VideoId).HasMaxLength(11).IsFixedLength();
            // A deleted item whose rating is kept is hidden from everything that does not ask for it, and does not block its video.
            e.HasQueryFilter(i => i.RemovedAt == null);
            e.HasIndex(i => i.VideoId).IsUnique().HasFilter("\"RemovedAt\" IS NULL");
            e.Ignore(i => i.ContentKind);
            e.Property(i => i.SubmittedUrl).HasMaxLength(2048);
            e.Property(i => i.FailureMessage).HasMaxLength(500);
            e.Property(i => i.LeaseOwner).HasMaxLength(100);
            e.Property(i => i.Title).HasMaxLength(500);
            e.Property(i => i.ChannelName).HasMaxLength(300);
            e.Property(i => i.ChannelUrl).HasMaxLength(500);
            e.Property(i => i.ThumbnailUrl).HasMaxLength(1000);
            e.HasIndex(i => new { i.Status, i.NextAttemptAt });
            e.Property(i => i.SuggestionState).HasDefaultValue(SuggestionState.Ready);
            e.Property(i => i.ReprocessState).HasDefaultValue(ReprocessState.None);
            e.Property(i => i.ReprocessAttempts).HasDefaultValue(0);
        });

        modelBuilder.Entity<Transcript>(e =>
        {
            e.ToTable("Transcripts");
            e.HasKey(t => t.ItemId);
            e.Property(t => t.ItemId).HasMaxLength(IdLength).IsFixedLength();
            e.HasOne<Item>().WithOne().HasForeignKey<Transcript>(t => t.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.Property(t => t.Language).HasMaxLength(35);
            e.Property(t => t.Segments).HasConversion(JsonColumn.Converter<TranscriptSegment>(), JsonColumn.Comparer<TranscriptSegment>());
            e.Ignore(t => t.SpokenWordCount);
        });

        modelBuilder.Entity<Gist>(e =>
        {
            e.ToTable("Gists");
            e.HasKey(g => g.ItemId);
            e.Property(g => g.ItemId).HasMaxLength(IdLength).IsFixedLength();
            e.HasOne<Item>().WithOne().HasForeignKey<Gist>(g => g.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.Property(g => g.Language).HasMaxLength(35);
            e.Property(g => g.Tldr).HasMaxLength(2000);
            e.Property(g => g.Audience).HasMaxLength(1000);
            e.Property(g => g.Provider).HasMaxLength(100);
            e.Property(g => g.Model).HasMaxLength(200);
            e.Property(g => g.UncoveredRanges).HasConversion(JsonColumn.Converter<TimeRange>(), JsonColumn.Comparer<TimeRange>());
            e.Property(g => g.Additions!).HasConversion(JsonColumn.Converter<Addition>(), JsonColumn.Comparer<Addition>());
            e.HasMany(g => g.KeyPoints).WithOne().HasForeignKey(k => k.GistItemId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(g => g.KeyPoints).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.HasMany(g => g.Tags).WithOne().HasForeignKey(t => t.GistItemId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(g => g.Tags).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<KeyPoint>(e =>
        {
            e.ToTable("KeyPoints");
            e.HasKey(k => new { k.GistItemId, k.Ordinal });
            e.Property(k => k.GistItemId).HasMaxLength(IdLength).IsFixedLength();
            e.Property(k => k.Text).HasMaxLength(1000);
            e.Property(k => k.Quote).HasMaxLength(1000);
        });

        modelBuilder.Entity<GistTag>(e =>
        {
            e.ToTable("GistTags");
            e.HasKey(t => new { t.GistItemId, t.Ordinal });
            e.Property(t => t.GistItemId).HasMaxLength(IdLength).IsFixedLength();
            e.Property(t => t.Name).HasMaxLength(TagRules.MaxLength);
            e.Property(t => t.Key).HasMaxLength(TagRules.MaxLength);
            e.HasIndex(t => new { t.GistItemId, t.Key }).IsUnique();
            e.HasIndex(t => t.Key);
        });

        modelBuilder.Entity<Suggestion>(e =>
        {
            e.ToTable("Suggestions");
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).HasMaxLength(IdLength).IsFixedLength();
            e.Property(s => s.ItemId).HasMaxLength(IdLength).IsFixedLength();
            e.HasOne<Item>().WithMany().HasForeignKey(s => s.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.Property(s => s.Reason).HasMaxLength(1000);
            e.Property(s => s.JumpTo).HasConversion(JsonColumn.Converter<JumpMark>(), JsonColumn.Comparer<JumpMark>());
            e.Property(s => s.TasteHash).HasMaxLength(HashLength);
            e.Property(s => s.RatingIds).HasConversion(JsonColumn.Converter<string>(), JsonColumn.Comparer<string>());
            e.Property(s => s.Provider).HasMaxLength(100);
            e.Property(s => s.Model).HasMaxLength(200);
        });

        modelBuilder.Entity<Rating>(e =>
        {
            e.ToTable("Ratings");
            e.HasKey(r => r.Id);
            e.Property(r => r.Id).HasMaxLength(IdLength).IsFixedLength();
            e.Property(r => r.ItemId).HasMaxLength(IdLength).IsFixedLength();
            e.HasIndex(r => r.ItemId).IsUnique();
            e.HasOne<Item>().WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.Property(r => r.Reasons).HasConversion(JsonColumn.Converter<RatingReason>(), JsonColumn.Comparer<RatingReason>());
            e.Property(r => r.Words).HasMaxLength(Rating.MaxWordsLength);
            e.Property(r => r.SuggestionId).HasMaxLength(IdLength).IsFixedLength();
            e.HasOne<Suggestion>().WithMany().HasForeignKey(r => r.SuggestionId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<TasteDescription>(e =>
        {
            e.ToTable("TasteDescription");
            e.HasKey(d => d.Id);
            e.Property(d => d.Id).ValueGeneratedNever();
            e.Property(d => d.Text).HasMaxLength(TasteText.MaxLength);
            e.Property(d => d.EditedFromDefaultHash).HasMaxLength(HashLength);
        });

        modelBuilder.Entity<TasteText>(e =>
        {
            e.ToTable("TasteTexts");
            e.HasKey(t => t.Hash);
            e.Property(t => t.Hash).HasMaxLength(HashLength);
            e.Property(t => t.Text).HasMaxLength(TasteText.MaxLength);
        });

        modelBuilder.Entity<TasteCheck>(e =>
        {
            e.ToTable("TasteChecks");
            e.HasKey(c => c.Id);
            e.Property(c => c.Id).HasMaxLength(IdLength).IsFixedLength();
            e.Property(c => c.Provider).HasMaxLength(100);
            e.Property(c => c.Model).HasMaxLength(200);
            e.Property(c => c.TasteHash).HasMaxLength(HashLength);
        });

        modelBuilder.Entity<CheckResult>(e =>
        {
            e.ToTable("CheckResults");
            e.HasKey(r => new { r.CheckId, r.RatingId });
            e.Property(r => r.CheckId).HasMaxLength(IdLength).IsFixedLength();
            e.Property(r => r.RatingId).HasMaxLength(IdLength).IsFixedLength();
            e.Ignore(r => r.Failed);
            e.HasOne<TasteCheck>().WithMany().HasForeignKey(r => r.CheckId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Rating>().WithMany().HasForeignKey(r => r.RatingId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LlmCallRecord>(e =>
        {
            e.ToTable("LlmCalls");
            e.HasKey(r => r.Id);
            e.Property(r => r.Id).HasMaxLength(IdLength).IsFixedLength();
            e.Property(r => r.ItemId).HasMaxLength(IdLength).IsFixedLength();
            e.HasOne<Item>().WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.SetNull);
            e.Property(r => r.CheckId).HasMaxLength(IdLength).IsFixedLength();
            e.HasOne<TasteCheck>().WithMany().HasForeignKey(r => r.CheckId).OnDelete(DeleteBehavior.SetNull);
            e.Property(r => r.Task).HasMaxLength(100);
            e.Property(r => r.Provider).HasMaxLength(100);
            e.Property(r => r.Model).HasMaxLength(200);
            e.Property(r => r.ErrorCode).HasMaxLength(100);
            e.Property(r => r.ReportedCost).HasPrecision(18, 8);
            e.Property(r => r.ReportedCostCurrency).HasMaxLength(16);
        });

        ConfigureProviderModel(modelBuilder);
    }

    /// <summary>Provider-specific column types.</summary>
    protected virtual void ConfigureProviderModel(ModelBuilder modelBuilder)
    {
    }
}
