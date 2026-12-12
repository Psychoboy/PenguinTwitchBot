using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261212210255_AddUsageEmoteImages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UsageEmoteImages",
            columns: table => new
            {
                Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ImageUrl = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                LastSeenUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsageEmoteImages", x => x.Name);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UsageEmoteImages");
    }
}
