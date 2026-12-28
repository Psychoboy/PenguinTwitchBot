using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261228132843_FishCatchLuckyCasts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "EatenFishTypeId",
            table: "FishCatches",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsExtraCatch",
            table: "FishCatches",
            type: "INTEGER",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EatenFishTypeId",
            table: "FishCatches");

        migrationBuilder.DropColumn(
            name: "IsExtraCatch",
            table: "FishCatches");
    }
}
