using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261211160722_AddUsageAnalytics : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UsageDailyCounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Day = table.Column<DateTime>(type: "TEXT", nullable: false),
                Category = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Item = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Viewer = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Count = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsageDailyCounts", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_UsageDailyCounts_Category_Day",
            table: "UsageDailyCounts",
            columns: new[] { "Category", "Day" });

        migrationBuilder.CreateIndex(
            name: "IX_UsageDailyCounts_Day_Category_Item_Viewer",
            table: "UsageDailyCounts",
            columns: new[] { "Day", "Category", "Item", "Viewer" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UsageDailyCounts");
    }
}
