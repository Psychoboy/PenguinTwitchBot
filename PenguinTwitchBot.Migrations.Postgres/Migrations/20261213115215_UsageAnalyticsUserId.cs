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
            SET "UserId" = m."UserId"
            FROM (SELECT lower("Username") AS "Login", MIN("UserId") AS "UserId" FROM "Viewers" GROUP BY lower("Username")) m
            WHERE "UsageDailyCounts"."UserId" <> '' AND lower("UsageDailyCounts"."UserId") = m."Login";
            """);

        migrationBuilder.Sql("""
            UPDATE "UsageDailyCounts"
            SET "Count" = r."Total"
            FROM (SELECT "Id",
                    SUM("Count") OVER (PARTITION BY "Day", "Category", "Item", "UserId") AS "Total",
                    ROW_NUMBER() OVER (PARTITION BY "Day", "Category", "Item", "UserId" ORDER BY "Id") AS "Rn",
                    COUNT(*) OVER (PARTITION BY "Day", "Category", "Item", "UserId") AS "N"
                  FROM "UsageDailyCounts") r
            WHERE "UsageDailyCounts"."Id" = r."Id" AND r."Rn" = 1 AND r."N" > 1;
            """);

        migrationBuilder.Sql("""
            DELETE FROM "UsageDailyCounts"
            WHERE "Id" IN (SELECT r."Id" FROM (
                SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "Day", "Category", "Item", "UserId" ORDER BY "Id") AS "Rn"
                FROM "UsageDailyCounts") r WHERE r."Rn" > 1);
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
