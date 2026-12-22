using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Winnow.Infrastructure.Persistence.Sqlite.Migrations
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
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "Ready");

            migrationBuilder.AddColumn<string>(
                name: "Additions",
                table: "Gists",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Suggestions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 26, nullable: false),
                    ItemId = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 26, nullable: false),
                    OfEarlierGist = table.Column<bool>(type: "INTEGER", nullable: false),
                    Verdict = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    CloseCall = table.Column<bool>(type: "INTEGER", nullable: false),
                    JumpTo = table.Column<string>(type: "TEXT", nullable: false),
                    WithAdditions = table.Column<bool>(type: "INTEGER", nullable: false),
                    TasteHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    RatingIds = table.Column<string>(type: "TEXT", nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<long>(type: "INTEGER", nullable: false)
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
                    Hash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Text = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    IsOwners = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<long>(type: "INTEGER", nullable: false)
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
                SELECT g."ItemId", g."ItemId", 0, g."Verdict", g."VerdictReason", 0,
                    COALESCE((SELECT json_group_array(json_object('Target', 'KeyPoint', 'Ordinal', m."Ordinal"))
                        FROM (SELECT k."Ordinal" FROM "KeyPoints" k WHERE k."GistItemId" = g."ItemId" AND k."WorthJumpingTo" ORDER BY k."Ordinal") m), '[]'),
                    0, NULL, '[]', g."Provider", g."Model", g."CreatedAt"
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
