using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261217114154_AddPlatformRouletteSubActions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "subactions_platform_join",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ActionTypeId = table.Column<Guid>(type: "TEXT", nullable: true),
                CatchActionTypeId = table.Column<Guid>(type: "TEXT", nullable: true),
                Index = table.Column<int>(type: "INTEGER", nullable: false),
                Text = table.Column<string>(type: "TEXT", nullable: false),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                SubActionTypes = table.Column<int>(type: "INTEGER", nullable: false),
                Username = table.Column<string>(type: "TEXT", nullable: false),
                Input = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subactions_platform_join", x => x.Id);
                table.ForeignKey(
                    name: "FK_subactions_platform_join_Actions_ActionTypeId",
                    column: x => x.ActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_subactions_platform_join_Actions_CatchActionTypeId",
                    column: x => x.CatchActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "subactions_platform_start_session",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ActionTypeId = table.Column<Guid>(type: "TEXT", nullable: true),
                CatchActionTypeId = table.Column<Guid>(type: "TEXT", nullable: true),
                Index = table.Column<int>(type: "INTEGER", nullable: false),
                Text = table.Column<string>(type: "TEXT", nullable: false),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                SubActionTypes = table.Column<int>(type: "INTEGER", nullable: false),
                DurationSeconds = table.Column<string>(type: "TEXT", nullable: false),
                ThemeOverrideId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subactions_platform_start_session", x => x.Id);
                table.ForeignKey(
                    name: "FK_subactions_platform_start_session_Actions_ActionTypeId",
                    column: x => x.ActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_subactions_platform_start_session_Actions_CatchActionTypeId",
                    column: x => x.CatchActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "subactions_platform_stop_session",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ActionTypeId = table.Column<Guid>(type: "TEXT", nullable: true),
                CatchActionTypeId = table.Column<Guid>(type: "TEXT", nullable: true),
                Index = table.Column<int>(type: "INTEGER", nullable: false),
                Text = table.Column<string>(type: "TEXT", nullable: false),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                SubActionTypes = table.Column<int>(type: "INTEGER", nullable: false),
                ClearQueue = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subactions_platform_stop_session", x => x.Id);
                table.ForeignKey(
                    name: "FK_subactions_platform_stop_session_Actions_ActionTypeId",
                    column: x => x.ActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_subactions_platform_stop_session_Actions_CatchActionTypeId",
                    column: x => x.CatchActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_subactions_platform_join_ActionTypeId",
            table: "subactions_platform_join",
            column: "ActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_platform_join_CatchActionTypeId",
            table: "subactions_platform_join",
            column: "CatchActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_platform_start_session_ActionTypeId",
            table: "subactions_platform_start_session",
            column: "ActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_platform_start_session_CatchActionTypeId",
            table: "subactions_platform_start_session",
            column: "CatchActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_platform_stop_session_ActionTypeId",
            table: "subactions_platform_stop_session",
            column: "ActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_platform_stop_session_CatchActionTypeId",
            table: "subactions_platform_stop_session",
            column: "CatchActionTypeId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "subactions_platform_join");

        migrationBuilder.DropTable(
            name: "subactions_platform_start_session");

        migrationBuilder.DropTable(
            name: "subactions_platform_stop_session");
    }
}
