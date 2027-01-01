using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games.Records;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Bot.Commands.Games.Records
{
    public sealed class GameRecordTests : IDisposable
    {
        private readonly SqliteServices _services = new();
        private readonly IDefaultCommandTriggerService _triggers = Substitute.For<IDefaultCommandTriggerService>();
        private readonly DisplayNameResolver _names;
        private readonly GameScoreService _scores;
        private readonly GameNightService _nights;

        public GameRecordTests()
        {
            _names = new DisplayNameResolver(_services.Scopes);
            _scores = new GameScoreService(_services.Scopes, _triggers, _names, NullLogger<GameScoreService>.Instance);
            _nights = new GameNightService(_services.Scopes, _scores, _triggers, _names, Substitute.For<IWebSocketMessenger>(), NullLogger<GameNightService>.Instance);
        }

        public void Dispose() => _services.Dispose();

        private static CommandEventArgs Player(string id, bool isTest = false) => new() { UserId = id, Name = $"login{id}", DisplayName = $"Name{id}", IsTest = isTest };

        private Task Play(string game, string user, int score, string? round = null, int? placement = null, double? time = null, bool win = false) =>
            _scores.RecordAsync(new(game, Player(user), score, win, Placement: placement, TimeSeconds: time, RoundId: round));

        private int Fired(string eventType) => _triggers.ReceivedCalls().Count(x => Equals(x.GetArguments()[1], eventType));

        [Fact]
        public async Task OnlyBeatingABestCountsAsARecord()
        {
            await Play(ScoredGames.Golf, "1", 50);
            Assert.Equal(0, Fired(DefaultCommandEventTypes.GamePersonalBest));
            Assert.Equal(0, Fired(DefaultCommandEventTypes.GameChannelRecord));

            await Play(ScoredGames.Golf, "1", 50);
            await Play(ScoredGames.Golf, "2", 50);
            Assert.Equal(0, Fired(DefaultCommandEventTypes.GameChannelRecord));

            await Play(ScoredGames.Golf, "2", 60);
            Assert.Equal(1, Fired(DefaultCommandEventTypes.GamePersonalBest));
            Assert.Equal(1, Fired(DefaultCommandEventTypes.GameChannelRecord));
            await _triggers.Received().TriggerDefaultCommandEventAsync("gamestats", DefaultCommandEventTypes.GameChannelRecord, Arg.Any<CommandEventArgs>(),
                Arg.Is<Dictionary<string, string>>(x => x["Score"] == "60" && x["PreviousScore"] == "50" && x["UserId"] == "2"));
        }

        [Fact]
        public async Task TimeTrialsRankTheFastestLap()
        {
            await Play(ScoredGames.TimeTrial, "1", 0, time: 12.5);
            await Play(ScoredGames.TimeTrial, "1", 0, time: 14);
            await Play(ScoredGames.TimeTrial, "2", 0, time: 11.25);
            await Play(ScoredGames.TimeTrial, "3", 0, time: 0);

            Assert.Equal(1, Fired(DefaultCommandEventTypes.GameChannelRecord));
            var leaders = await _scores.GetLeadersAsync(ScoredGames.Find("tt")!, null, "best", 10);
            Assert.Equal(["2", "1"], leaders.Select(x => x.UserId));
            Assert.Equal(12.5, leaders[1].BestTime);
            Assert.Equal("no time", ScoredGames.FormatValue(ScoredGames.Find("tt")!, 0, null));
        }

        [Fact]
        public async Task TestAndAnonymousPlaysAreNotSaved()
        {
            await _scores.RecordAsync(new(ScoredGames.Plinko, Player("1", isTest: true), 10, true));
            await _scores.RecordAsync(new(ScoredGames.Plinko, Player(""), 10, true));

            Assert.Equal(0, await _services.QueryAsync(x => x.GameScores.CountAsync()));
        }

        [Theory]
        [InlineData("best", "1")]
        [InlineData("wins", "2")]
        [InlineData("plays", "3")]
        public async Task LeadersCanBeSorted(string sort, string expected)
        {
            await Play(ScoredGames.Parachute, "1", 100);
            await Play(ScoredGames.Parachute, "2", 80, win: true);
            await Play(ScoredGames.Parachute, "3", 10);
            await Play(ScoredGames.Parachute, "3", 20);
            await Play(ScoredGames.Plinko, "4", 500, win: true);

            var leaders = await _scores.GetLeadersAsync(ScoredGames.Find("parachute")!, DateTime.UtcNow.AddDays(-1), sort, 10);

            Assert.Equal(3, leaders.Count);
            Assert.Equal(expected, leaders[0].UserId);
        }

        [Fact]
        public async Task ClearingOneGameLeavesTheOthers()
        {
            await Play(ScoredGames.Parachute, "1", 100);
            await Play(ScoredGames.Plinko, "1", 5);

            await _scores.ClearAsync(ScoredGames.Find("parachute")!);

            Assert.Equal(ScoredGames.Plinko, Assert.Single(await _scores.GetPlayerStatsAsync("1")).Game.Key);
        }

        [Fact]
        public void WeeksStartOnMonday()
        {
            Assert.Equal(new DateTime(2026, 12, 28), ScoredGames.StartOfWeek(new DateTime(2027, 1, 3, 23, 0, 0, DateTimeKind.Utc)));
            Assert.Equal(new DateTime(2027, 1, 4), ScoredGames.StartOfWeek(new DateTime(2027, 1, 4, 0, 0, 0, DateTimeKind.Utc)));
        }

        private static GameScore Result(string round, string user, int score, int? placement = null) =>
            new() { RoundId = round, UserId = user, Username = user, Score = score, Placement = placement };

        [Fact]
        public void GameNightCountsTheBestResultAndSharesTiedPlaces()
        {
            var standings = GameNightService.Rank(
            [
                Result("a", "1", 20), Result("a", "1", 90), Result("a", "2", 90), Result("a", "3", 40), Result("a", "4", 0),
                Result("b", "3", 50),
                new GameScore { RoundId = null, UserId = "4", Username = "4", Score = 1000 }
            ], [10, 7, 5, 3, 1]);

            Assert.Equal(["3", "1", "2", "4"], standings.Select(x => x.UserId));
            Assert.Equal([15, 10, 10, 1], standings.Select(x => x.Points));
            Assert.Equal([1, 2, 2, 4], standings.Select(x => x.Place));
        }

        [Fact]
        public void RacesRankByFinishBeforeHeatLosers()
        {
            var standings = GameNightService.Rank(
                [Result("a", "1", 10, placement: 2), Result("a", "2", 5, placement: 1), Result("a", "3", 50)], [10, 7, 5]);

            Assert.Equal(["2", "1", "3"], standings.Select(x => x.UserId));
        }

        [Fact]
        public async Task GameNightOnlyCountsItsOwnGamesAndIsKept()
        {
            await Play(ScoredGames.Golf, "9", 100, round: "before");
            await _nights.StartAsync("Friday", [ScoredGames.Golf], null);
            await Assert.ThrowsAsync<InvalidOperationException>(() => _nights.StartAsync("Again", null, null));
            await Play(ScoredGames.Golf, "1", 30, round: "r1");
            await Play(ScoredGames.Golf, "2", 20, round: "r1");
            await Play(ScoredGames.Golf, "3", 99);
            await Play(ScoredGames.Plinko, "4", 99, round: "r2");

            // A new service has nothing in memory, like after a restart.
            var restarted = new GameNightService(_services.Scopes, _scores, _triggers, _names, Substitute.For<IWebSocketMessenger>(), NullLogger<GameNightService>.Instance);
            var ended = await restarted.EndAsync();

            Assert.Equal(["1", "2"], ended.Standings.Select(x => x.UserId));
            Assert.Equal(1, Fired(DefaultCommandEventTypes.GameNightEnded));
            Assert.Null(await _nights.GetCurrentAsync());
            var saved = Assert.Single(await _nights.GetHistoryAsync(10));
            Assert.Equal([10, 7], saved.Standings.Select(x => x.Points));
        }

        [Fact]
        public async Task PrizeWinnersCanBeSearchedAndCleared()
        {
            var winners = new PrizeWinnerService(_services.Scopes, NullLogger<PrizeWinnerService>.Instance);
            await winners.RecordAsync(new() { Game = PrizeGames.Wheel, SourceName = "Prizes", Label = "Big Hat" });
            await winners.RecordAsync(new() { Game = PrizeGames.Wheel, SourceName = "Viewers", Label = "Waddles", UserId = "5", Username = "waddles" });
            await winners.RecordAsync(new() { Game = PrizeGames.UfoClaw, SourceName = "Prizes", Label = "Hat" });

            var (items, total) = await winners.GetAsync(PrizeGames.Wheel, "hat", 1, 10);
            Assert.Equal(1, total);
            Assert.Equal("Big Hat", items[0].Label);

            await winners.ClearAsync(PrizeGames.Wheel);
            Assert.Equal(0, (await winners.GetAsync(PrizeGames.Wheel, null, 1, 10)).Total);
            Assert.Equal(1, (await winners.GetAsync(PrizeGames.UfoClaw, null, 1, 10)).Total);
        }
    }
}
