using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261224130259_FishingBonusEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "ExtraCatchChance",
            table: "FishingSettings",
            type: "double precision",
            nullable: false,
            defaultValue: 0.01);

        migrationBuilder.AddColumn<double>(
            name: "PredatorChance",
            table: "FishingSettings",
            type: "double precision",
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
