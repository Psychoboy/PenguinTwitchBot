using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing
{
    public sealed class FishingProgressTests : IDisposable
    {
        private sealed class Clock(DateTimeOffset now) : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = now;
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private static readonly DateTime Start = new(2027, 1, 5, 18, 0, 0, DateTimeKind.Utc);

        private readonly SqliteServices _services = new();
        private readonly Clock _clock = new(Start);
        private readonly IGameSettingsService _settings = Substitute.For<IGameSettingsService>();
        private readonly ConcurrentDictionary<string, string> _stored = new();
        private readonly IFishingService _fishing = Substitute.For<IFishingService>();
        private readonly IPointsSystem _points = Substitute.For<IPointsSystem>();
        private readonly IFishingFrenzyService _frenzy = Substitute.For<IFishingFrenzyService>();
        private readonly IFishingHabitsService _habits = Substitute.For<IFishingHabitsService>();
        private readonly IDefaultCommandTriggerService _triggers = Substitute.For<IDefaultCommandTriggerService>();
        private readonly FishType _common = new() { Id = Guid.NewGuid(), Name = "Carp", Rarity = FishRarity.Common, Categories = [new() { Id = Guid.NewGuid(), Category = "River" }] };
        private readonly FishType _epic = new() { Id = Guid.NewGuid(), Name = "Marlin", Rarity = FishRarity.Epic };

        public FishingProgressTests()
        {
            _settings.GetDoubleSetting(default!, default!, default).ReturnsForAnyArgs(x => x.ArgAt<double>(2));
            _settings.GetStringSetting(default!, default!, default!).ReturnsForAnyArgs(x => _stored.GetValueOrDefault(x.ArgAt<string>(1), x.ArgAt<string>(2)));
            _settings.SetStringSetting(default!, default!, default!).ReturnsForAnyArgs(x => { _stored[x.ArgAt<string>(1)] = x.ArgAt<string>(2); return Task.CompletedTask; });
            _fishing.AddGoldToUser(default!, default!, default).ReturnsForAnyArgs(true);
            _services.AddAsync(_common, _epic).GetAwaiter().GetResult();
        }

        public void Dispose() => _services.Dispose();

        private ChannelStreamService Streams() =>
            new(Substitute.For<IServiceBackbone>(), _services.Scopes, _settings, NullLogger<ChannelStreamService>.Instance, _clock);

        private FishingSeasonService Seasons() =>
            new(_services.Scopes, _habits, _triggers, new DisplayNameResolver(_services.Scopes), NullLogger<FishingSeasonService>.Instance);

        private FishingGoalService Goals(ChannelStreamService? streams = null) =>
            new(_services.Scopes, _fishing, Seasons(), streams ?? Streams(), _triggers, _points, NullLogger<FishingGoalService>.Instance, _clock);

        private FishingChannelGoalService ChannelGoal(ChannelStreamService streams) =>
            new(_services.Scopes, _settings, streams, _frenzy, _triggers, Substitute.For<IServiceBackbone>(), Substitute.For<IWebSocketMessenger>(),
                NullLogger<FishingChannelGoalService>.Instance, _clock);

        private Task Catch(string user, FishType? fish = null, int gold = 10, double weight = 1, int stars = 1, DateTime? at = null) =>
            _services.AddAsync(new FishCatch
            {
                Id = Guid.NewGuid(), UserId = user, Username = $"login{user}", FishTypeId = (fish ?? _common).Id,
                GoldEarned = gold, Weight = weight, Stars = stars, CaughtAt = at ?? _clock.Now.UtcDateTime
            });

        [Fact]
        public async Task ARestartWithinTheGapIsTheSameStream()
        {
            var streams = Streams();
            await streams.MarkOnlineAsync();
            var first = (await streams.GetCurrentAsync())!.Id;

            _clock.Now = _clock.Now.AddHours(3.9);
            // A new service has nothing in memory, like after the bot restarts too.
            streams = Streams();
            await streams.MarkOnlineAsync();
            Assert.Equal(first, (await streams.GetCurrentAsync())!.Id);

            _clock.Now = _clock.Now.AddHours(4.1);
            await streams.MarkOnlineAsync(ending: true);
            Assert.Equal(first, (await streams.GetCurrentAsync())!.Id);
            await streams.MarkOnlineAsync();
            Assert.NotEqual(first, (await streams.GetCurrentAsync())!.Id);
            Assert.Equal(2, (await streams.GetRecentAsync(10)).Count);
        }

        [Theory]
        [InlineData(FishingGoalType.Catches, 3, null, null, null)]
        [InlineData(FishingGoalType.Catches, 1, FishRarity.Rare, null, null)]
        [InlineData(FishingGoalType.Catches, 2, null, "river", null)]
        [InlineData(FishingGoalType.Catches, 1, null, null, 3)]
        [InlineData(FishingGoalType.Species, 2, null, null, null)]
        [InlineData(FishingGoalType.Gold, 120, null, null, null)]
        [InlineData(FishingGoalType.SingleWeight, 50, null, null, null)]
        public async Task GoalsMeasureWhatTheyAskFor(FishingGoalType type, double exact, FishRarity? rarity, string? category, int? stars)
        {
            await Catch("1", at: Start.AddDays(-30), gold: 999, weight: 999, stars: 5);
            await Catch("1");
            await Catch("1");
            await Catch("1", _epic, gold: 100, weight: 50, stars: 3);
            await Catch("2", _epic, gold: 5000, weight: 500, stars: 5);
            var goals = Goals();
            await goals.SaveGoalAsync(new() { Name = "Exact", Type = type, Period = FishingGoalPeriod.Week, Target = exact, MinRarity = rarity, Category = category, MinStars = stars });
            await goals.SaveGoalAsync(new() { Name = "Over", Type = type, Period = FishingGoalPeriod.Week, Target = exact + 1, MinRarity = rarity, Category = category, MinStars = stars });

            Assert.Equal("Exact", Assert.Single(await goals.CompleteGoalsAsync("1", "login1")).Name);
            Assert.All(await goals.GetProgressAsync("1"), x => Assert.Equal(exact, x.Current));
        }

        [Fact]
        public async Task AGoalCompletesOncePerPeriodEvenWhenCastsOverlap()
        {
            var streams = Streams();
            await streams.MarkOnlineAsync();
            await Catch("1");
            var goals = Goals(streams);
            await goals.SaveGoalAsync(new() { Name = "One fish", Type = FishingGoalType.Catches, Period = FishingGoalPeriod.Stream, Target = 1, GoldReward = 50 });

            var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => goals.CompleteGoalsAsync("1", "login1")));
            Assert.Single(results.SelectMany(x => x));
            await _fishing.Received(1).AddGoldToUser("1", "login1", 50);

            _clock.Now = _clock.Now.AddDays(1);
            await streams.MarkOnlineAsync();
            Assert.Empty(await goals.CompleteGoalsAsync("1", "login1"));
            await Catch("1");
            Assert.Single(await goals.CompleteGoalsAsync("1", "login1"));
        }

        [Fact]
        public async Task AFailedGoldPaymentDoesNotStopTheOtherRewards()
        {
            var tickets = new PointType { Id = Guid.NewGuid(), Name = "Tickets" };
            _points.GetPointTypes().Returns([tickets]);
            _fishing.AddGoldToUser(default!, default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException());
            var goals = Goals();
            await goals.SaveGoalAsync(new()
            {
                Name = "First", Type = FishingGoalType.Catches, Period = FishingGoalPeriod.Week, Target = 0.5, GoldReward = 5, PointRewards = [new(tickets.Id, 2)]
            });
            await goals.SaveGoalAsync(new() { Name = "Second", Type = FishingGoalType.Catches, Period = FishingGoalPeriod.Week, Target = 1, SortOrder = 1 });
            Assert.Equal(1, (await goals.GetGoalsAsync())[0].Target);

            await Catch("1");
            Assert.Equal(2, (await goals.CompleteGoalsAsync("1", "login1")).Count);
            await _points.Received(1).AddPointsByUserId("1", tickets.Id, 2);
        }

        [Fact]
        public async Task AGoalPaysEveryPointTypeItNames()
        {
            PointType tickets = new() { Id = Guid.NewGuid(), Name = "Tickets" }, coins = new() { Id = Guid.NewGuid(), Name = "Coins" };
            var deleted = Guid.NewGuid();
            _points.GetPointTypes().Returns([tickets, coins]);
            _points.AddPointsByUserId("1", tickets.Id, 2).ThrowsAsync(new InvalidOperationException());
            await Catch("1");
            await Goals().SaveGoalAsync(new()
            {
                Name = "One fish", Type = FishingGoalType.Catches, Period = FishingGoalPeriod.Week, Target = 1,
                PointRewards = [new(tickets.Id, 2), new(deleted, 9), new(coins.Id, 1500)]
            });

            // A new service reads the goal back from the database.
            var goals = Goals();
            var goal = Assert.Single(await goals.CompleteGoalsAsync("1", "login1"));
            Assert.Empty(await goals.CompleteGoalsAsync("1", "login1"));

            await _points.Received(1).AddPointsByUserId("1", tickets.Id, 2);
            await _points.Received(1).AddPointsByUserId("1", coins.Id, 1500);
            await _points.DidNotReceive().AddPointsByUserId(Arg.Any<string>(), deleted, Arg.Any<long>());
            await goals.TriggerCompletedAsync("1", "login1", "Name1", goal);
            await _triggers.Received(1).TriggerDefaultCommandEventAsync("fishgoals", DefaultCommandEventTypes.FishingGoalCompleted,
                Arg.Any<CommandEventArgs>(), Arg.Is<Dictionary<string, string>>(x => x["Points"] == "2 Tickets, 1,500 Coins"));
        }

        [Theory]
        [InlineData(5, 1, true)]
        [InlineData(0, 1, false)]
        [InlineData(5, 2, false)]
        public async Task SavingAGoalChecksItsPoints(long amount, int copies, bool saved)
        {
            var type = new PointType { Id = Guid.NewGuid(), Name = "Tickets" };
            _points.GetPointTypes().Returns([type]);
            var goals = Goals();
            var controller = new FishingGoalsAdminController(goals, ChannelGoal(Streams()), _fishing, Streams(), _points);
            FishingGoalDto Goal(Guid pointType) => new(Guid.Empty, "Goal", FishingGoalType.Catches, FishingGoalPeriod.Week, 1, null, null, null, 0,
                [.. Enumerable.Repeat(new FishingGoalPointReward(pointType, amount), copies)], true, 0);

            await controller.Save(Goal(type.Id));
            await controller.Save(Goal(Guid.NewGuid()));

            Assert.Equal(saved ? 1 : 0, (await goals.GetGoalsAsync()).Count);
        }

        [Fact]
        public void StreaksBreakAfterAMissedStream()
        {
            var recent = Enumerable.Range(0, 5).Select(i => new ChannelStream { StartedAtUtc = Start.AddDays(-i) }).ToList();
            DateTime In(int stream) => recent[stream].StartedAtUtc.AddHours(1);

            Assert.Equal(3, FishingGoalService.CountStreak(recent, [In(0), In(0), In(1), In(2), In(4)]));
            Assert.Equal(2, FishingGoalService.CountStreak(recent, [In(1), In(2)]));
            Assert.Equal(0, FishingGoalService.CountStreak(recent, [In(2), In(3)]));
            Assert.Equal(1, FishingGoalService.CountStreak(recent, [In(0)]));
        }

        [Fact]
        public async Task EveryonesStreaksMatchTheirOwn()
        {
            var streams = Streams();
            for (var i = 0; i < 4; i++)
            {
                await streams.MarkOnlineAsync();
                await Catch("always");
                if (i < 3) await Catch("notyet");
                if (i is 0 or 3) await Catch("missed");
                if (i == 0) await Catch("gone");
                _clock.Now = _clock.Now.AddDays(1);
            }
            var goals = Goals(streams);

            var all = (await goals.GetStreaksAsync(10)).ToDictionary(x => x.UserId, x => x.Streams);

            Assert.Equal(new Dictionary<string, int> { ["always"] = 4, ["notyet"] = 3, ["missed"] = 1 }, all);
            foreach (var (user, streak) in all) Assert.Equal(streak, await goals.GetStreakAsync(user));
            Assert.Equal(0, await goals.GetStreakAsync("gone"));
        }

        [Fact]
        public async Task EndingASeasonSavesStandingsThenClearsPlayers()
        {
            await Catch("1", gold: 100, weight: 5);
            await Catch("1", gold: 50, weight: 9);
            await Catch("2", _epic, gold: 120, weight: 40);
            await _services.AddAsync(new FishingGold { Id = Guid.NewGuid(), UserId = "1", Username = "login1", TotalGold = 7 });
            var seasons = Seasons();

            var season = await seasons.EndSeasonAsync(" 2027 ");

            Assert.Equal("2027", season.Name);
            Assert.Equal(0, await _services.QueryAsync(x => x.FishCatches.CountAsync()));
            Assert.Equal(0, await _services.QueryAsync(x => x.FishingGolds.CountAsync()));
            await _services.QueryAsync(x => x.FishTypes.ExecuteDeleteAsync());

            var saved = (await seasons.GetSeasonAsync(season.Id))!;
            Assert.Equal(["1", "2"], saved.Standings.Where(x => x.Board == FishingSeasonBoards.Gold).OrderBy(x => x.Rank).Select(x => x.UserId));
            var heaviest = saved.Standings.Single(x => x.Board == FishingSeasonBoards.Heaviest && x.Rank == 1);
            Assert.Equal(("Marlin", 40d), (heaviest.FishName, heaviest.Value));
            var mine = Assert.Single(await seasons.GetPlayerSeasonsAsync("1"));
            Assert.Equal((150L, 2, 9d, "Carp"), (mine.Gold, mine.Catches, mine.HeaviestWeight, mine.HeaviestFishName));
            Assert.Equal(season.Id, (await seasons.GetCurrentStartAsync()).PreviousSeasonId);
            await _triggers.Received(1).TriggerDefaultCommandEventAsync("fishstats", DefaultCommandEventTypes.FishingSeasonEnded, Arg.Any<CommandEventArgs>(),
                Arg.Is<Dictionary<string, string>>(x => x["First"] == "login1" && x["Second"] == "login2" && x["Third"] == ""));
        }

        [Fact]
        public async Task AFailedSeasonSaveDeletesNothing()
        {
            await Catch("1");
            await _services.QueryAsync(x => x.Database.ExecuteSqlRawAsync("DROP TABLE FishingSeasonStandings"));

            await Assert.ThrowsAnyAsync<Exception>(() => Seasons().EndSeasonAsync("2027"));

            Assert.Equal(1, await _services.QueryAsync(x => x.FishCatches.CountAsync()));
            Assert.Equal(0, await _services.QueryAsync(x => x.FishingSeasons.CountAsync()));
        }

        [Fact]
        public async Task TheChannelGoalFiresOnceAndSurvivesARestart()
        {
            var streams = Streams();
            await streams.MarkOnlineAsync();
            var goal = ChannelGoal(streams);
            await goal.SaveSettingsAsync(new() { Enabled = true, Target = 3 });
            for (var i = 0; i < 2; i++)
            {
                await Catch("1");
                await goal.OnCatchAsync("1", "login1", "Name1");
            }
            goal = ChannelGoal(streams);
            Assert.Equal(2, (await goal.GetStatusAsync()).Current);
            await _frenzy.DidNotReceiveWithAnyArgs().StartFrenzyAsync(default!, default);

            for (var i = 0; i < 2; i++)
            {
                await Catch("2");
                await goal.OnCatchAsync("2", "login2", "Name2");
            }

            Assert.True((await goal.GetStatusAsync()).Reached);
            await _frenzy.ReceivedWithAnyArgs(1).StartFrenzyAsync(default!, default);
            await _triggers.Received(1).TriggerDefaultCommandEventAsync("fishgoals", DefaultCommandEventTypes.FishingChannelGoalReached,
                Arg.Any<CommandEventArgs>(), Arg.Any<Dictionary<string, string>>());

            _clock.Now = _clock.Now.AddDays(1);
            await streams.MarkOnlineAsync();
            await Catch("1");
            await goal.OnCatchAsync("1", "login1", "Name1");
            var next = await goal.GetStatusAsync();
            Assert.Equal((1, false), (next.Current, next.Reached));
        }

        [Fact]
        public async Task AFrenzyThatFailsToStartIsTriedAgain()
        {
            var goal = ChannelGoal(Streams());
            await goal.SaveSettingsAsync(new() { Enabled = true, Target = 1 });
            _frenzy.StartFrenzyAsync(default!, default).ReturnsForAnyArgs(
                _ => throw new InvalidOperationException(), _ => new FishingFrenzyState { Name = "Goal" });

            await Catch("1");
            await goal.OnCatchAsync("1", "login1", "Name1");
            Assert.True((await goal.GetStatusAsync()).FrenzyWaiting);

            await goal.StartOwedFrenzyAsync();
            await goal.StartOwedFrenzyAsync();
            Assert.False((await goal.GetStatusAsync()).FrenzyWaiting);
            await _frenzy.ReceivedWithAnyArgs(2).StartFrenzyAsync(default!, default);
        }

        [Fact]
        public async Task ARunningFrenzyIsNotCutShort()
        {
            var goal = ChannelGoal(Streams());
            await goal.SaveSettingsAsync(new() { Enabled = true, Target = 1, WhenReached = "raise", RaisePercent = 50 });
            _frenzy.GetActiveFrenzy().Returns(new FishingFrenzyState { Name = "Running" });

            await Catch("1");
            await goal.OnCatchAsync("1", "login1", "Name1");
            await _frenzy.DidNotReceiveWithAnyArgs().StartFrenzyAsync(default!, default);
            var status = await goal.GetStatusAsync();
            Assert.Equal((2, 1, true), (status.Target, status.TimesReached, status.FrenzyWaiting));

            _frenzy.GetActiveFrenzy().Returns((FishingFrenzyState?)null);
            await goal.StartOwedFrenzyAsync();
            await goal.StartOwedFrenzyAsync();
            await _frenzy.ReceivedWithAnyArgs(1).StartFrenzyAsync(default!, default);
        }
    }
}
