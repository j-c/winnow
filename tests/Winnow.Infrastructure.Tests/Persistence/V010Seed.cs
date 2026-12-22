using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Winnow.Infrastructure.Persistence;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>
/// A database as v0.1.0 leaves it: only the first migration, and rows written with SQL because the classes have moved on. One finished
/// item for each verdict (the Skim one marks key points 2 and 3), one failed and one queued.
/// </summary>
internal static class V010Seed
{
    public const string Watch = "01JD0000000000000000000001";
    public const string Skim = "01JD0000000000000000000002";
    public const string Skip = "01JD0000000000000000000003";
    public const string Failed = "01JD0000000000000000000004";
    public const string Rating = "01JD0000000000000000000009";
    public const string Call = "01JD0000000000000000000008";
    public const string Queued = "01JD0000000000000000000005";

    public static readonly DateTimeOffset CreatedAt = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);

    public static async Task CreateAsync(IDbContextFactory<WinnowDbContext> factory)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.GetService<IMigrator>().MigrateAsync("Initial");
        var postgres = db.Database.IsNpgsql();
        string Time(DateTimeOffset at) => postgres ? $"'{at:yyyy-MM-dd HH:mm:ss}+00'" : at.UtcTicks.ToString(CultureInfo.InvariantCulture);
        string Bool(bool value) => postgres ? (value ? "TRUE" : "FALSE") : (value ? "1" : "0");

        List<string> statements = [];
        void Item(string id, string video, string status) => statements.Add(
            $"""
            INSERT INTO "Items" ("Id", "VideoId", "SubmittedUrl", "Status", "Retryable", "Attempts", "CreatedAt", "UpdatedAt", "Title", "DurationSeconds")
            VALUES ('{id}', '{video}', 'https://youtu.be/{video}', '{status}', {Bool(false)}, 0, {Time(CreatedAt)}, {Time(CreatedAt)}, 'Title of {video}', 600)
            """);
        void Gist(string id, string verdict, params int[] marked)
        {
            statements.Add(
                $"""
                INSERT INTO "Gists" ("ItemId", "Language", "Tldr", "Verdict", "VerdictReason", "Audience", "Completeness", "UncoveredRanges", "Provider", "Model", "CreatedAt")
                VALUES ('{id}', 'en', 'The TL;DR.', '{verdict}', 'Why {verdict}.', 'Everyone.', 'Full', '[]', 'main', 'model-x', {Time(CreatedAt)})
                """);
            for (var n = 1; n <= 3; n++)
            {
                statements.Add(
                    $"""
                    INSERT INTO "KeyPoints" ("GistItemId", "Ordinal", "Text", "StartSeconds", "Quote", "WorthJumpingTo")
                    VALUES ('{id}', {n}, 'Point {n}', {n * 100}, NULL, {Bool(marked.Contains(n))})
                    """);
            }
        }

        Item(Watch, "v010watch01", "Done");
        Item(Skim, "v010skim001", "Done");
        Item(Skip, "v010skip001", "Done");
        Item(Failed, "v010failed1", "Failed");
        Item(Queued, "v010queued1", "Queued");
        Gist(Watch, "Watch");
        Gist(Skim, "Skim", 2, 3);
        Gist(Skip, "Skip");
        statements.Add(
            $"""
            INSERT INTO "LlmCalls" ("Id", "ItemId", "Task", "Provider", "Model", "InputTokens", "OutputTokens", "TotalTokens", "LatencyMs", "Outcome", "CreatedAt")
            VALUES ('{Call}', '{Skip}', 'gist', 'main', 'model-x', 1000, 200, 1200, 5, 'Success', {Time(CreatedAt)})
            """);
        foreach (var statement in statements)
        {
#pragma warning disable EF1002 // Constants of this class only.
            await db.Database.ExecuteSqlRawAsync(statement.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal));
#pragma warning restore EF1002
        }

        // The steps of spec 003 are published one by one: somebody may have rated before the later migrations came.
        await db.GetService<IMigrator>().MigrateAsync("Ratings");
#pragma warning disable EF1002
        await db.Database.ExecuteSqlRawAsync(
            $"""
            INSERT INTO "Ratings" ("Id", "ItemId", "Verdict", "Reasons", "Words", "SuggestionId", "RatedAt")
            VALUES ('{Rating}', '{Skip}', 'Watch', '["NeededTheDetail"]', 'my words', '{Skip}', {Time(CreatedAt)})
            """);
#pragma warning restore EF1002
    }
}
