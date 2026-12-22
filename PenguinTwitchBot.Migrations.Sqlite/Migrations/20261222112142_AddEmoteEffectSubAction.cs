using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261222112142_AddEmoteEffectSubAction : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "subactions_emote_effect",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ActionTypeId = table.Column<Guid>(type: "TEXT", nullable: true),
                CatchActionTypeId = table.Column<Guid>(type: "TEXT", nullable: true),
                Index = table.Column<int>(type: "INTEGER", nullable: false),
                Text = table.Column<string>(type: "TEXT", nullable: false),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                SubActionTypes = table.Column<int>(type: "INTEGER", nullable: false),
                Effect = table.Column<string>(type: "TEXT", nullable: false),
                Emotes = table.Column<string>(type: "TEXT", nullable: false),
                Count = table.Column<string>(type: "TEXT", nullable: false),
                DurationMs = table.Column<string>(type: "TEXT", nullable: false),
                Size = table.Column<string>(type: "TEXT", nullable: false),
                Spin = table.Column<string>(type: "TEXT", nullable: false),
                SpellText = table.Column<string>(type: "TEXT", nullable: false),
                IgnoreLimits = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subactions_emote_effect", x => x.Id);
                table.ForeignKey(
                    name: "FK_subactions_emote_effect_Actions_ActionTypeId",
                    column: x => x.ActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_subactions_emote_effect_Actions_CatchActionTypeId",
                    column: x => x.CatchActionTypeId,
                    principalTable: "Actions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_subactions_emote_effect_ActionTypeId",
            table: "subactions_emote_effect",
            column: "ActionTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_subactions_emote_effect_CatchActionTypeId",
            table: "subactions_emote_effect",
            column: "CatchActionTypeId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "subactions_emote_effect");
    }
}
