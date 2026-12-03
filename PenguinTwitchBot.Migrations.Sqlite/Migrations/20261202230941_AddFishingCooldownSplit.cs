using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261202230941_AddFishingCooldownSplit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "AnnounceCooldownInChat",
            table: "FishingSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "NormalCooldownSeconds",
            table: "FishingSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "TournamentCooldownSeconds",
            table: "FishingSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AnnounceCooldownInChat",
            table: "FishingSettings");

        migrationBuilder.DropColumn(
            name: "NormalCooldownSeconds",
            table: "FishingSettings");

        migrationBuilder.DropColumn(
            name: "TournamentCooldownSeconds",
            table: "FishingSettings");
    }
}
