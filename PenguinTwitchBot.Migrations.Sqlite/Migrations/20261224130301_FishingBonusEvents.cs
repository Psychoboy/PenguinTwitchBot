using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261224130301_FishingBonusEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "ExtraCatchChance",
            table: "FishingSettings",
            type: "REAL",
            nullable: false,
            defaultValue: 0.01);

        migrationBuilder.AddColumn<double>(
            name: "PredatorChance",
            table: "FishingSettings",
            type: "REAL",
            nullable: false,
            defaultValue: 0.01);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ExtraCatchChance",
            table: "FishingSettings");

        migrationBuilder.DropColumn(
            name: "PredatorChance",
            table: "FishingSettings");
    }
}
