using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Winnow.Infrastructure.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class SeparateVerdicts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SuggestionState",
                table: "Items",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Ready");

            migrationBuilder.AddColumn<string>(
                name: "Additions",
                table: "Gists",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Suggestions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character(26)", fixedLength: true, maxLength: 26, nullable: false),
                    ItemId = table.Column<string>(type: "character(26)", fixedLength: true, maxLength: 26, nullable: false),
                    OfEarlierGist = table.Column<bool>(type: "boolean", nullable: false),
                    Verdict = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    CloseCall = table.Column<bool>(type: "boolean", nullable: false),
                    JumpTo = table.Column<string>(type: "jsonb", nullable: false),
                    WithAdditions = table.Column<bool>(type: "boolean", nullable: false),
                    TasteHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    RatingIds = table.Column<string>(type: "jsonb", nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suggestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Suggestions_Items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TasteTexts",
                columns: table => new
                {
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    IsOwners = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TasteTexts", x => x.Hash);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Suggestions_ItemId",
                table: "Suggestions",
                column: "ItemId");

            // Every verdict of v0.1.0 becomes the suggestion of its item. The item's own ID is a valid one for it, and older than any
            // later suggestion. The columns it came from go afterwards.
            migrationBuilder.Sql(
                """
                INSERT INTO "Suggestions" ("Id", "ItemId", "OfEarlierGist", "Verdict", "Reason", "CloseCall", "JumpTo", "WithAdditions", "TasteHash", "RatingIds", "Provider", "Model", "CreatedAt")
                SELECT g."ItemId", g."ItemId", FALSE, g."Verdict", g."VerdictReason", FALSE,
                    COALESCE((SELECT jsonb_agg(jsonb_build_object('Target', 'KeyPoint', 'Ordinal', k."Ordinal") ORDER BY k."Ordinal")
                        FROM "KeyPoints" k WHERE k."GistItemId" = g."ItemId" AND k."WorthJumpingTo"), '[]'::jsonb),
                    FALSE, NULL, '[]'::jsonb, g."Provider", g."Model", g."CreatedAt"
                FROM "Gists" g;
                """);

            migrationBuilder.DropColumn(
                name: "WorthJumpingTo",
                table: "KeyPoints");

            migrationBuilder.DropColumn(
                name: "Verdict",
                table: "Gists");

            migrationBuilder.DropColumn(
                name: "VerdictReason",
                table: "Gists");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("This migration cannot be undone without losing suggestions. Go back by restoring a backup (docs/deployment.md).");
    }
}
