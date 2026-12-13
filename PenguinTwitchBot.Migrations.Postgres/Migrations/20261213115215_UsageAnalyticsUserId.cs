using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261213115215_UsageAnalyticsUserId : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_UsageDailyCounts_Day_Category_Item_Viewer",
            table: "UsageDailyCounts");

        migrationBuilder.RenameColumn(
            name: "Viewer",
            table: "UsageDailyCounts",
            newName: "UserId");

        migrationBuilder.Sql("""
            UPDATE "UsageDailyCounts"
            SET "UserId" = (SELECT v."UserId" FROM "Viewers" v WHERE lower(v."Username") = lower("UsageDailyCounts"."UserId") LIMIT 1)
            WHERE "UserId" <> '' AND EXISTS (SELECT 1 FROM "Viewers" v WHERE lower(v."Username") = lower("UsageDailyCounts"."UserId"));
            """);

        migrationBuilder.Sql("""
            UPDATE "UsageDailyCounts"
            SET "Count" = (SELECT SUM(d."Count") FROM "UsageDailyCounts" d
                WHERE d."Day" = "UsageDailyCounts"."Day" AND d."Category" = "UsageDailyCounts"."Category"
                  AND d."Item" = "UsageDailyCounts"."Item" AND d."UserId" = "UsageDailyCounts"."UserId")
            WHERE "Id" IN (SELECT r."Id" FROM (
                SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "Day", "Category", "Item", "UserId" ORDER BY "Id") AS rn,
                       COUNT(*) OVER (PARTITION BY "Day", "Category", "Item", "UserId") AS n
                FROM "UsageDailyCounts") r WHERE r.rn = 1 AND r.n > 1);
            """);

        migrationBuilder.Sql("""
            DELETE FROM "UsageDailyCounts"
            WHERE "Id" IN (SELECT r."Id" FROM (
                SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "Day", "Category", "Item", "UserId" ORDER BY "Id") AS rn
                FROM "UsageDailyCounts") r WHERE r.rn > 1);
            """);

        migrationBuilder.CreateIndex(
            name: "IX_UsageDailyCounts_Day_Category_Item_UserId",
            table: "UsageDailyCounts",
            columns: new[] { "Day", "Category", "Item", "UserId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "UserId",
            table: "UsageDailyCounts",
            newName: "Viewer");

        migrationBuilder.RenameIndex(
            name: "IX_UsageDailyCounts_Day_Category_Item_UserId",
            table: "UsageDailyCounts",
            newName: "IX_UsageDailyCounts_Day_Category_Item_Viewer");
    }
}
