using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Winnow.Infrastructure.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class Tags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReprocessAfter",
                table: "Items",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReprocessAttempts",
                table: "Items",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ReprocessFailure",
                table: "Items",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReprocessState",
                table: "Items",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.CreateTable(
                name: "GistTags",
                columns: table => new
                {
                    GistItemId = table.Column<string>(type: "character(26)", fixedLength: true, maxLength: 26, nullable: false),
                    Ordinal = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GistTags", x => new { x.GistItemId, x.Ordinal });
                    table.ForeignKey(
                        name: "FK_GistTags_Gists_GistItemId",
                        column: x => x.GistItemId,
                        principalTable: "Gists",
                        principalColumn: "ItemId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GistTags_GistItemId_Key",
                table: "GistTags",
                columns: new[] { "GistItemId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GistTags_Key",
                table: "GistTags",
                column: "Key");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GistTags");

            migrationBuilder.DropColumn(
                name: "ReprocessAfter",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "ReprocessAttempts",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "ReprocessFailure",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "ReprocessState",
                table: "Items");
        }
    }
}
