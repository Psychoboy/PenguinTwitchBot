using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261211160726_AddUsageAnalytics : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UsageDailyCounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Day = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Item = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Viewer = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Count = table.Column<long>(type: "bigint", nullable: false)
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
