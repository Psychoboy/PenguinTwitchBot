using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261212210257_AddUsageEmoteImages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UsageEmoteImages",
            columns: table => new
            {
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ImageUrl = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                LastSeenUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsageEmoteImages", x => x.Name);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UsageEmoteImages");
    }
}
