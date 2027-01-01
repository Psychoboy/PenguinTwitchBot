using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PenguinTwitchBot.Migrations.Postgres.Migrations;

/// <inheritdoc />
public partial class _20270101191050_GameRecordsSeasonsGoals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ChannelStreams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                LastOnlineAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChannelStreams", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FishingGoalCompletions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FishingGoalId = table.Column<Guid>(type: "uuid", nullable: false),
                GoalName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                UserId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Username = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                PeriodKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                GoldAwarded = table.Column<int>(type: "integer", nullable: false),
                CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FishingGoalCompletions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FishingGoals",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                Period = table.Column<int>(type: "integer", nullable: false),
                Target = table.Column<double>(type: "double precision", nullable: false),
                MinRarity = table.Column<int>(type: "integer", nullable: true),
                Category = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                MinStars = table.Column<int>(type: "integer", nullable: true),
                GoldReward = table.Column<int>(type: "integer", nullable: false),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FishingGoals", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FishingSeasons",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EndedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PlayerCount = table.Column<int>(type: "integer", nullable: false),
                TotalCatches = table.Column<int>(type: "integer", nullable: false),
                TotalGold = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FishingSeasons", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "GameNights",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Games = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                PlacePoints = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EndedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GameNights", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "GameScores",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Game = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                UserId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Username = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Score = table.Column<int>(type: "integer", nullable: false),
                IsWin = table.Column<bool>(type: "boolean", nullable: false),
                IsBullseye = table.Column<bool>(type: "boolean", nullable: false),
                Placement = table.Column<int>(type: "integer", nullable: true),
                TimeSeconds = table.Column<double>(type: "double precision", nullable: true),
                RoundId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                IsPersonalBest = table.Column<bool>(type: "boolean", nullable: false),
                IsChannelRecord = table.Column<bool>(type: "boolean", nullable: false),
                PlayedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GameScores", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PrizeWinners",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Game = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                SourceName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Label = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                UserId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                Username = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                WonAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PrizeWinners", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FishingSeasonPlayers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FishingSeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Username = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                GoldRank = table.Column<int>(type: "integer", nullable: false),
                Gold = table.Column<long>(type: "bigint", nullable: false),
                Catches = table.Column<int>(type: "integer", nullable: false),
                Species = table.Column<int>(type: "integer", nullable: false),
                HeaviestWeight = table.Column<double>(type: "double precision", nullable: false),
                HeaviestFishName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FishingSeasonPlayers", x => x.Id);
                table.ForeignKey(
                    name: "FK_FishingSeasonPlayers_FishingSeasons_FishingSeasonId",
                    column: x => x.FishingSeasonId,
                    principalTable: "FishingSeasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "FishingSeasonStandings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FishingSeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                Board = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Rank = table.Column<int>(type: "integer", nullable: false),
                UserId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Username = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Value = table.Column<double>(type: "double precision", nullable: false),
                FishName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                Stars = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FishingSeasonStandings", x => x.Id);
                table.ForeignKey(
                    name: "FK_FishingSeasonStandings_FishingSeasons_FishingSeasonId",
                    column: x => x.FishingSeasonId,
                    principalTable: "FishingSeasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "GameNightStandings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                GameNightId = table.Column<Guid>(type: "uuid", nullable: false),
                Place = table.Column<int>(type: "integer", nullable: false),
                UserId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Username = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Points = table.Column<int>(type: "integer", nullable: false),
                Rounds = table.Column<int>(type: "integer", nullable: false),
                RoundWins = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GameNightStandings", x => x.Id);
                table.ForeignKey(
                    name: "FK_GameNightStandings_GameNights_GameNightId",
                    column: x => x.GameNightId,
                    principalTable: "GameNights",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChannelStreams_StartedAtUtc",
            table: "ChannelStreams",
            column: "StartedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_FishingGoalCompletions_CompletedAtUtc",
            table: "FishingGoalCompletions",
            column: "CompletedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_FishingGoalCompletions_FishingGoalId_UserId_PeriodKey",
            table: "FishingGoalCompletions",
            columns: new[] { "FishingGoalId", "UserId", "PeriodKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FishingGoalCompletions_UserId",
            table: "FishingGoalCompletions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_FishingSeasonPlayers_FishingSeasonId_UserId",
            table: "FishingSeasonPlayers",
            columns: new[] { "FishingSeasonId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FishingSeasonPlayers_UserId",
            table: "FishingSeasonPlayers",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_FishingSeasons_EndedAtUtc",
            table: "FishingSeasons",
            column: "EndedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_FishingSeasonStandings_FishingSeasonId_Board_Rank",
            table: "FishingSeasonStandings",
            columns: new[] { "FishingSeasonId", "Board", "Rank" });

        migrationBuilder.CreateIndex(
            name: "IX_GameNights_StartedAtUtc",
            table: "GameNights",
            column: "StartedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_GameNightStandings_GameNightId_Place",
            table: "GameNightStandings",
            columns: new[] { "GameNightId", "Place" });

        migrationBuilder.CreateIndex(
            name: "IX_GameScores_Game_UserId",
            table: "GameScores",
            columns: new[] { "Game", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_GameScores_PlayedAtUtc",
            table: "GameScores",
            column: "PlayedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_GameScores_RoundId",
            table: "GameScores",
            column: "RoundId");

        migrationBuilder.CreateIndex(
            name: "IX_GameScores_UserId",
            table: "GameScores",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_PrizeWinners_Game_WonAtUtc",
            table: "PrizeWinners",
            columns: new[] { "Game", "WonAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ChannelStreams");

        migrationBuilder.DropTable(
            name: "FishingGoalCompletions");

        migrationBuilder.DropTable(
            name: "FishingGoals");

        migrationBuilder.DropTable(
            name: "FishingSeasonPlayers");

        migrationBuilder.DropTable(
            name: "FishingSeasonStandings");

        migrationBuilder.DropTable(
            name: "GameNightStandings");

        migrationBuilder.DropTable(
            name: "GameScores");

        migrationBuilder.DropTable(
            name: "PrizeWinners");

        migrationBuilder.DropTable(
            name: "FishingSeasons");

        migrationBuilder.DropTable(
            name: "GameNights");
    }
}
