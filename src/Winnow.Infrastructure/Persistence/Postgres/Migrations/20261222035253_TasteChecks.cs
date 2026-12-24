using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Winnow.Infrastructure.Persistence.Postgres.Migrations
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
                type: "character(26)",
                fixedLength: true,
                maxLength: 26,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TasteChecks",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character(26)", fixedLength: true, maxLength: 26, nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Total = table.Column<int>(type: "integer", nullable: false),
                    Done = table.Column<int>(type: "integer", nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TasteHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    InputTokens = table.Column<int>(type: "integer", nullable: false),
                    OutputTokens = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TasteChecks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CheckResults",
                columns: table => new
                {
                    CheckId = table.Column<string>(type: "character(26)", fixedLength: true, maxLength: 26, nullable: false),
                    RatingId = table.Column<string>(type: "character(26)", fixedLength: true, maxLength: 26, nullable: false),
                    OwnersVerdict = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Watched = table.Column<bool>(type: "boolean", nullable: false),
                    DefaultVerdict = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    DefaultCloseCall = table.Column<bool>(type: "boolean", nullable: false),
                    CurrentVerdict = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    CurrentCloseCall = table.Column<bool>(type: "boolean", nullable: false)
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
