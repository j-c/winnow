using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Winnow.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class TasteChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CheckId",
                table: "LlmCalls",
                type: "TEXT",
                fixedLength: true,
                maxLength: 26,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TasteChecks",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 26, nullable: false),
                    State = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Total = table.Column<int>(type: "INTEGER", nullable: false),
                    Done = table.Column<int>(type: "INTEGER", nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    TasteHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    InputTokens = table.Column<int>(type: "INTEGER", nullable: false),
                    OutputTokens = table.Column<int>(type: "INTEGER", nullable: false),
                    StartedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    EndedAt = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TasteChecks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CheckResults",
                columns: table => new
                {
                    CheckId = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 26, nullable: false),
                    RatingId = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 26, nullable: false),
                    OwnersVerdict = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Watched = table.Column<bool>(type: "INTEGER", nullable: false),
                    DefaultVerdict = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                    DefaultCloseCall = table.Column<bool>(type: "INTEGER", nullable: false),
                    CurrentVerdict = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                    CurrentCloseCall = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckResults", x => new { x.CheckId, x.RatingId });
                    table.ForeignKey(
                        name: "FK_CheckResults_Ratings_RatingId",
                        column: x => x.RatingId,
                        principalTable: "Ratings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CheckResults_TasteChecks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "TasteChecks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LlmCalls_CheckId",
                table: "LlmCalls",
                column: "CheckId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckResults_RatingId",
                table: "CheckResults",
                column: "RatingId");

            migrationBuilder.AddForeignKey(
                name: "FK_LlmCalls_TasteChecks_CheckId",
                table: "LlmCalls",
                column: "CheckId",
                principalTable: "TasteChecks",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LlmCalls_TasteChecks_CheckId",
                table: "LlmCalls");

            migrationBuilder.DropTable(
                name: "CheckResults");

            migrationBuilder.DropTable(
                name: "TasteChecks");

            migrationBuilder.DropIndex(
                name: "IX_LlmCalls_CheckId",
                table: "LlmCalls");

            migrationBuilder.DropColumn(
                name: "CheckId",
                table: "LlmCalls");
        }
    }
}
