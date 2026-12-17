using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261217024604_FishCatchBonusConditions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "BoostModeActive",
            table: "FishCatches",
            type: "boolean",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "FrenzyActive",
            table: "FishCatches",
            type: "boolean",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BoostModeActive",
            table: "FishCatches");

        migrationBuilder.DropColumn(
            name: "FrenzyActive",
            table: "FishCatches");
    }
}
