using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261217032532_ViewerUserIds : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_UserRegisteredVoices_Username",
            table: "UserRegisteredVoices");

        migrationBuilder.DropIndex(
            name: "IX_BannedViewers_Username",
            table: "BannedViewers");

        migrationBuilder.AddColumn<string>(
            name: "UserId",
            table: "UserRegisteredVoices",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "UserId",
            table: "GiveawayWinners",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "UserId",
            table: "GiveawayExclusions",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "UserId",
            table: "BannedViewers",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateIndex(
            name: "IX_UserRegisteredVoices_UserId",
            table: "UserRegisteredVoices",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_BannedViewers_UserId",
            table: "BannedViewers",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_UserRegisteredVoices_UserId",
            table: "UserRegisteredVoices");

        migrationBuilder.DropIndex(
            name: "IX_BannedViewers_UserId",
            table: "BannedViewers");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "UserRegisteredVoices");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "GiveawayWinners");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "GiveawayExclusions");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "BannedViewers");

        migrationBuilder.CreateIndex(
            name: "IX_UserRegisteredVoices_Username",
            table: "UserRegisteredVoices",
            column: "Username");

        migrationBuilder.CreateIndex(
            name: "IX_BannedViewers_Username",
            table: "BannedViewers",
            column: "Username");
    }
}
