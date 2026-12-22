using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261222132140_AddPeopleFish : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PersonImageSource",
            table: "FishTypes",
            type: "character varying(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "PersonOverrides",
            table: "FishTypes",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "PersonRole",
            table: "FishTypes",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PersonUserId",
            table: "FishTypes",
            type: "character varying(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_FishTypes_PersonUserId",
            table: "FishTypes",
            column: "PersonUserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_FishTypes_PersonUserId",
            table: "FishTypes");

        migrationBuilder.DropColumn(
            name: "PersonImageSource",
            table: "FishTypes");

        migrationBuilder.DropColumn(
            name: "PersonOverrides",
            table: "FishTypes");

        migrationBuilder.DropColumn(
            name: "PersonRole",
            table: "FishTypes");

        migrationBuilder.DropColumn(
            name: "PersonUserId",
            table: "FishTypes");
    }
}
