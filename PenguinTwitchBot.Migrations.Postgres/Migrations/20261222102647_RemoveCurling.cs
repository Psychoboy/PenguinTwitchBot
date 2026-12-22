using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261222102647_RemoveCurling : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM \"DefaultCommands\" WHERE \"ModuleName\" = 'Curling';");

        migrationBuilder.DropTable(
            name: "subactions_curling_slide");

        migrationBuilder.DropTable(
            name: "subactions_curling_start_session");

        migrationBuilder.DropTable(
            name: "subactions_curling_stop_session");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "subactions_curling_slide",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActionTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                CatchActionTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                Index = table.Column<int>(type: "integer", nullable: false),
                SubActionTypes = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false),
                EmoteOrImage = table.Column<string>(type: "text", nullable: false),
                Power = table.Column<string>(type: "text", nullable: false),
                ThemeOverrideId = table.Column<string>(type: "text", nullable: false),
                Username = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subactions_curling_slide", x => x.Id);
                table.ForeignKey(
                    name: "FK_subactions_curling_slide_Actions_ActionTypeId",
                    column: x => x.ActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_subactions_curling_slide_Actions_CatchActionTypeId",
                    column: x => x.CatchActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "subactions_curling_start_session",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActionTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                CatchActionTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                Index = table.Column<int>(type: "integer", nullable: false),
                SubActionTypes = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false),
                DurationSeconds = table.Column<string>(type: "text", nullable: false),
                ThemeOverrideId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subactions_curling_start_session", x => x.Id);
                table.ForeignKey(
                    name: "FK_subactions_curling_start_session_Actions_ActionTypeId",
                    column: x => x.ActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_subactions_curling_start_session_Actions_CatchActionTypeId",
                    column: x => x.CatchActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "subactions_curling_stop_session",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActionTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                CatchActionTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                Index = table.Column<int>(type: "integer", nullable: false),
                SubActionTypes = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false),
                ClearQueue = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subactions_curling_stop_session", x => x.Id);
                table.ForeignKey(
                    name: "FK_subactions_curling_stop_session_Actions_ActionTypeId",
                    column: x => x.ActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_subactions_curling_stop_session_Actions_CatchActionTypeId",
                    column: x => x.CatchActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_subactions_curling_slide_ActionTypeId",
            table: "subactions_curling_slide",
            column: "ActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_curling_slide_CatchActionTypeId",
            table: "subactions_curling_slide",
            column: "CatchActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_curling_start_session_ActionTypeId",
            table: "subactions_curling_start_session",
            column: "ActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_curling_start_session_CatchActionTypeId",
            table: "subactions_curling_start_session",
            column: "CatchActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_curling_stop_session_ActionTypeId",
            table: "subactions_curling_stop_session",
            column: "ActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_curling_stop_session_CatchActionTypeId",
            table: "subactions_curling_stop_session",
            column: "CatchActionTypeId");
    }
}
