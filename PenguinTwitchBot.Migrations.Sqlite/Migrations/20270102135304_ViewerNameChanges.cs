using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20270102135304_ViewerNameChanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ViewerNameChanges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                OldUsername = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                NewUsername = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                OldDisplayName = table.Column<string>(type: "TEXT", nullable: false),
                NewDisplayName = table.Column<string>(type: "TEXT", nullable: false),
                ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ViewerNameChanges", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ViewerNameChanges_OldUsername",
            table: "ViewerNameChanges",
            column: "OldUsername");

        migrationBuilder.CreateIndex(
            name: "IX_ViewerNameChanges_UserId",
            table: "ViewerNameChanges",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ViewerNameChanges");
    }
}
