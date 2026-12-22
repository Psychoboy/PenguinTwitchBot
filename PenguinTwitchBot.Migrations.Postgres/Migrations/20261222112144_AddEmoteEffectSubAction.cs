using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261222112144_AddEmoteEffectSubAction : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "subactions_emote_effect",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActionTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                CatchActionTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                Index = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                SubActionTypes = table.Column<int>(type: "integer", nullable: false),
                Effect = table.Column<string>(type: "text", nullable: false),
                Emotes = table.Column<string>(type: "text", nullable: false),
                Count = table.Column<string>(type: "text", nullable: false),
                DurationMs = table.Column<string>(type: "text", nullable: false),
                Size = table.Column<string>(type: "text", nullable: false),
                Spin = table.Column<string>(type: "text", nullable: false),
                SpellText = table.Column<string>(type: "text", nullable: false),
                IgnoreLimits = table.Column<bool>(type: "boolean", nullable: false)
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
