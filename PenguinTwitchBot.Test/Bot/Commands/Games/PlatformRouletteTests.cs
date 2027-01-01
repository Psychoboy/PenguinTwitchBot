using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Platform;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Services;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Games
{
    public class PlatformRoundPlannerTests
    {
        [Fact]
        public void EveryPadIsLastEquallyOften_WhateverThePlayersPick()
        {
            var random = new Random(1234);
            var wins = new int[5];
            const int rounds = 50_000;
            for (var i = 0; i < rounds; i++)
            {
                var plan = PlatformRoundPlanner.Plan([9, 1, 0, 3, 1], 4, suspense: true, random);
                var survivor = Enumerable.Range(1, 5).Except(plan.FallenPads).ToList();
                if (survivor.Count == 1) wins[survivor[0] - 1]++;
            }

            var tallies = new List<int> { wins[0], wins[1], wins[3], wins[4] };
            foreach (var tally in tallies)
            {
                Assert.InRange(tally / (double)rounds, 0.19, 0.21);
            }
        }

        [Fact]
        public void EmptyLastPad_MeansNobodyWins()
        {
            var random = new Random(7);
            var sawNoWinner = false;
            for (var i = 0; i < 200 && !sawNoWinner; i++)
            {
                var plan = PlatformRoundPlanner.Plan([1, 0, 0, 0, 0], 4, suspense: false, random);
                if (plan.WinningPad == null)
                {
                    sawNoWinner = true;
                    Assert.Contains(1, plan.FallenPads);
                    Assert.Equal(1, plan.FallenPads[^1]);
                }
                else
                {
                    Assert.Equal(1, plan.WinningPad);
                    Assert.Equal(4, plan.FallenPads.Count);
                }
            }
            Assert.True(sawNoWinner);
        }

        [Fact]
        public void FallingStopsOnceNobodyIsLeft()
        {
            var random = new Random(99);
            for (var i = 0; i < 100; i++)
            {
                var plan = PlatformRoundPlanner.Plan([0, 2, 0, 0, 0, 0], 4, suspense: true, random);
                if (plan.WinningPad == null)
                {
                    Assert.Equal(2, plan.FallenPads[^1]);
                    Assert.Equal(plan.FallenPads.Count, plan.Events.Count(e => e.Type == PlatformEventTypes.Fall));
                }
            }
        }

        [Fact]
        public void SuspenseAddsFakeOutsAndAStandoff_WithoutHintingTheFallingPad()
        {
            var plan = PlatformRoundPlanner.Plan([2, 2, 2, 2, 2, 2, 2, 2], 4, suspense: true, new Random(5));

            Assert.Equal(7, plan.FallenPads.Count);
            Assert.Equal(2, plan.Events.Count(e => e.Type == PlatformEventTypes.FakeOut));
            Assert.Single(plan.Events, e => e.Type == PlatformEventTypes.Standoff);
            var shakes = plan.Events.Where(e => e.Type == PlatformEventTypes.Shake).ToList();
            Assert.All(shakes, s => Assert.True(s.Pads.Count > 1));
            Assert.Equal(plan.Events.Max(e => e.AtMs + e.DurationMs) + PlatformRoundPlanner.SettleMs, plan.TotalMs);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void NothingHappensForTheGap_AfterEachFallFinishes(bool suspense)
        {
            var plan = PlatformRoundPlanner.Plan([2, 2, 2, 2, 2, 2], 4, suspense, new Random(9));
            var falls = plan.Events.Where(e => e.Type == PlatformEventTypes.Fall).ToList();

            foreach (var fall in falls.SkipLast(1))
            {
                var fallEnd = fall.AtMs + fall.DurationMs;
                var nextStart = plan.Events.Where(e => e.AtMs > fall.AtMs).Min(e => e.AtMs);
                Assert.Equal(fallEnd + 4000, nextStart);
            }
        }

        [Fact]
        public void PlainRound_OnlyShakesThePadAboutToFall()
        {
            var plan = PlatformRoundPlanner.Plan([1, 1, 1, 1, 1], 3, suspense: false, new Random(3));

            Assert.DoesNotContain(plan.Events, e => e.Type is PlatformEventTypes.FakeOut or PlatformEventTypes.Standoff);
            var shakes = plan.Events.Where(e => e.Type == PlatformEventTypes.Shake).Select(e => e.Pads.Single()).ToList();
            Assert.Equal(plan.FallenPads, shakes);
        }

        [Fact]
        public void PickPad_ChoosesAnEmptiestPad()
        {
            var random = new Random(11);
            for (var i = 0; i < 50; i++)
            {
                Assert.Contains(PlatformRoundPlanner.PickPad([2, 1, 3, 1], random), new[] { 2, 4 });
            }
        }

        [Fact]
        public void Score_IsPerPadOutlastedPlusTheWinBonus()
        {
            var plan = new PlatformRoundPlan(5, [3, 1, 5, 2], 4, [], 1000);
            var settings = new PlatformRouletteGameSettings { WinScore = 25, ScorePerPadOutlasted = 2 };
            var players = new[]
            {
                Player(1, "A", 3),
                Player(2, "B", 2),
                Player(3, "C", 4),
                Player(4, "D", 4),
            };

            var results = PlatformRouletteService.ScoreRound(plan, players, settings);

            Assert.Equal([0, 6, 33, 33], results.Select(r => r.Score));
            Assert.Equal([false, false, true, true], results.Select(r => r.Won));
        }

        private static PlatformPlayer Player(int id, string name, int pad) =>
            new(id, new CommandEventArgs { UserId = $"u{id}", Name = name.ToLowerInvariant(), DisplayName = name }, pad, "", "#fff");

        [Fact]
        public void Score_HasNoCap_AndNeverOverflows()
        {
            var plan = new PlatformRoundPlan(8, [1, 2, 3, 4, 5, 6, 7], 8, [], 1000);
            var big = new PlatformRouletteGameSettings { WinScore = 1_000_000, ScorePerPadOutlasted = 250_000 };
            Assert.Equal(2_750_000, PlatformRouletteService.ScoreRound(plan, [Player(1, "A", 8)], big).Single().Score);

            var huge = new PlatformRouletteGameSettings { WinScore = int.MaxValue, ScorePerPadOutlasted = int.MaxValue };
            Assert.Equal(int.MaxValue, PlatformRouletteService.ScoreRound(plan, [Player(1, "A", 8)], huge).Single().Score);
        }

        [Theory]
        [InlineData("3 Kappa", true, 3, "Kappa")]
        [InlineData("Kappa 3", true, 3, "Kappa")]
        [InlineData("3", true, 3, null)]
        [InlineData("9 Kappa", true, null, "9")]
        [InlineData("3 Kappa", false, null, "Kappa")]
        [InlineData("", true, null, null)]
        public void ParseInput_ReadsAnOptionalPadAndEmote(string input, bool allowChoice, int? pad, string? emote)
        {
            var (parsedPad, parsedEmote) = PlatformRouletteService.ParseInput(input, allowChoice, 5);
            Assert.Equal(pad, parsedPad);
            Assert.Equal(emote, parsedEmote);
        }

        [Fact]
        public void FormatWinners_CoversNoPlayersNoWinnersAndWinners()
        {
            Assert.Equal("Nobody hopped on a pad this time.", PlatformRouletteService.FormatWinners([], 0));
            Assert.Equal("Nobody made it to the last pad!", PlatformRouletteService.FormatWinners([], 4));
            var winner = new PlatformPlayerResult(Player(1, "Alice", 2), 4, true, 33);
            Assert.Equal("Alice survived on pad 2 with a score of 33!", PlatformRouletteService.FormatWinners([winner], 4));
        }
    }

    public class PlatformRouletteServiceTests
    {
        private readonly Mock<IServiceBackbone> _backbone = new();
        private readonly Mock<IDefaultCommandTriggerService> _triggers = new();
        private readonly Mock<IWebSocketMessenger> _ws = new();
        private readonly Mock<global::PenguinTwitchBot.Bot.Commands.Games.Records.IGameScoreService> _scores = new();
        private readonly Mock<global::PenguinTwitchBot.Bot.Overlay.Credits.ICreditsEventCollector> _credits = new();
        private readonly DropGamesSettings _settings = new();
        private readonly IDropRegistry _registry = new DropRegistry(NullLogger<DropRegistry>.Instance);

        public PlatformRouletteServiceTests()
        {
            DropGamesSettingsService.EnsureStockThemes(_settings);
            _settings.Platform.GameEnabled = true;
            _settings.Platform.AnnounceSessionStatusInChat = true;
        }

        private PlatformRouletteService CreateService()
        {
            var settingsService = new Mock<IDropGamesSettingsService>();
            settingsService.Setup(s => s.GetSettingsAsync()).ReturnsAsync(_settings);
            return new PlatformRouletteService(
                _backbone.Object,
                new Mock<ICommandHandler>().Object,
                _triggers.Object,
                new Mock<IEmoteService>().Object,
                _ws.Object,
                new Mock<IPenguinDispatcher>().Object,
                settingsService.Object,
                _registry,
                NullLogger<PlatformRouletteService>.Instance,
                gameScoreService: _scores.Object,
                creditsCollector: _credits.Object)
            {
                Delay = (_, _) => Task.CompletedTask,
                QueuedRoundDelay = TimeSpan.Zero
            };
        }

        private static CommandEventArgs Viewer(string userId, string name) => new()
        {
            UserId = userId,
            Name = name.ToLowerInvariant(),
            DisplayName = name,
            Command = "platform"
        };

        [Fact]
        public async Task FirstCommand_OpensARound_AndEachViewerJoinsOnce()
        {
            using var service = CreateService();

            Assert.True(await service.JoinAsync(Viewer("1", "Alice"), "2"));
            Assert.False(await service.JoinAsync(Viewer("1", "AliceRenamed"), "3"));
            Assert.True(await service.JoinAsync(Viewer("2", "Bob"), null));

            var session = service.GetCurrentSession();
            Assert.NotNull(session);
            Assert.Equal(2, session!.TotalDrops);
            Assert.Contains(DropGameType.Platform, _registry.GetActiveSessionTypes());
            await service.StopSessionAsync("test");
        }

        [Fact]
        public async Task WithAutoStartOff_TheCommandReplies_AndNoRoundOpens()
        {
            _settings.Platform.AutoStartOnCommand = false;
            using var service = CreateService();

            Assert.False(await service.JoinAsync(Viewer("1", "Alice"), null));

            Assert.Null(service.GetCurrentSession());
            _backbone.Verify(b => b.SendChatMessage(It.Is<string>(m => m.Contains("no Platforms Roulette round open"))), Times.Once);
        }

        [Fact]
        public async Task FinishedRound_FiresOneOutcomePerPlayer_WithScore_AndNeverPaysPoints()
        {
            using var service = CreateService();
            await service.JoinAsync(Viewer("1", "Alice"), "1");
            await service.JoinAsync(Viewer("2", "Bob"), "2");
            await service.JoinAsync(Viewer("3", "Cara"), "3");

            await service.CloseJoiningAsync();
            await service.RoundTask;

            _triggers.Verify(t => t.TriggerDefaultCommandEventAsync("platform", DefaultCommandEventTypes.PlatformStart, It.IsAny<CommandEventArgs>(), It.IsAny<Dictionary<string, string>>()), Times.Once);
            foreach (var userId in new[] { "1", "2", "3" })
            {
                _triggers.Verify(t => t.TriggerDefaultCommandEventAsync("platform",
                    It.Is<string>(e => e == DefaultCommandEventTypes.PlatformWin || e == DefaultCommandEventTypes.PlatformLose),
                    It.Is<CommandEventArgs>(a => a.UserId == userId),
                    It.Is<Dictionary<string, string>>(v => v["UserId"] == userId && v.ContainsKey("Score"))), Times.Once);
            }
            _triggers.Verify(t => t.TriggerDefaultCommandEventAsync("platform", DefaultCommandEventTypes.PlatformEnd, It.IsAny<CommandEventArgs>(),
                It.Is<Dictionary<string, string>>(v => v["PlayerCount"] == "3" && v["Stopped"] == "False")), Times.Once);
            _backbone.Verify(b => b.SendChatMessage(It.Is<string>(m => m.StartsWith("Platforms Roulette is over!"))), Times.Once);
            Assert.DoesNotContain(DropGameType.Platform, _registry.GetActiveSessionTypes());
            Assert.Null(service.GetCurrentSession());
            Assert.Equal(3, _scores.Invocations.Count);
            Assert.Equal(_scores.Invocations.Count(x => ((global::PenguinTwitchBot.Bot.Commands.Games.Records.GameScoreEntry)x.Arguments[0]!).IsWin), _credits.Invocations.Count);
        }

        [Fact]
        public async Task StoppedRound_FiresNoOutcomes_OnlyAStoppedEnd()
        {
            using var service = CreateService();
            await service.JoinAsync(Viewer("1", "Alice"), null);
            service.Delay = (_, ct) => Task.Delay(Timeout.Infinite, ct);
            await service.CloseJoiningAsync();

            Assert.NotNull(await service.StopSessionAsync("Mod"));
            await service.RoundTask;

            _triggers.Verify(t => t.TriggerDefaultCommandEventAsync("platform", It.Is<string>(e => e == DefaultCommandEventTypes.PlatformWin || e == DefaultCommandEventTypes.PlatformLose), It.IsAny<CommandEventArgs>(), It.IsAny<Dictionary<string, string>>()), Times.Never);
            _triggers.Verify(t => t.TriggerDefaultCommandEventAsync("platform", DefaultCommandEventTypes.PlatformEnd, It.IsAny<CommandEventArgs>(), It.Is<Dictionary<string, string>>(v => v["Stopped"] == "True")), Times.Once);
            Assert.Empty(_scores.Invocations);
            Assert.Null(await service.StopSessionAsync("Mod"));
        }

        [Fact]
        public async Task StopAfterTheFalls_IsIgnored_AndEveryOutcomeStillFires()
        {
            using var service = CreateService();
            DropGameSessionDto? stopResult = new();
            _triggers.Setup(t => t.TriggerDefaultCommandEventAsync("platform", It.Is<string>(e => e == DefaultCommandEventTypes.PlatformWin || e == DefaultCommandEventTypes.PlatformLose),
                    It.IsAny<CommandEventArgs>(), It.IsAny<Dictionary<string, string>>()))
                .Returns(async () => { stopResult = await service.StopSessionAsync("Mod"); });
            await service.JoinAsync(Viewer("1", "Alice"), "1");
            await service.JoinAsync(Viewer("2", "Bob"), "2");

            await service.CloseJoiningAsync();
            await service.RoundTask;

            Assert.Null(stopResult);
            _triggers.Verify(t => t.TriggerDefaultCommandEventAsync("platform", It.Is<string>(e => e == DefaultCommandEventTypes.PlatformWin || e == DefaultCommandEventTypes.PlatformLose),
                It.IsAny<CommandEventArgs>(), It.IsAny<Dictionary<string, string>>()), Times.Exactly(2));
            _triggers.Verify(t => t.TriggerDefaultCommandEventAsync("platform", DefaultCommandEventTypes.PlatformEnd, It.IsAny<CommandEventArgs>(),
                It.Is<Dictionary<string, string>>(v => v["Stopped"] == "False")), Times.Once);
        }

        [Fact]
        public async Task OpeningARoundWhileOneIsRunning_DoesNotQueueAnother()
        {
            using var service = CreateService();
            await service.JoinAsync(Viewer("1", "Alice"), null);
            service.Delay = (_, ct) => Task.Delay(Timeout.Infinite, ct);
            await service.CloseJoiningAsync();

            await service.OpenRoundIfIdleAsync("Dashboard");
            Assert.False(await service.JoinAsync(Viewer("2", "Bob"), null));

            Assert.Equal(0, service.GetQueuedSessionCount());
            await service.StopSessionAsync("Mod");
        }

        [Fact]
        public async Task EmptyRound_EndsWithoutFalling()
        {
            using var service = CreateService();
            await service.StartSessionAsync(30, triggeredBy: "Mod");

            await service.CloseJoiningAsync();

            _backbone.Verify(b => b.SendChatMessage(It.Is<string>(m => m.Contains("Nobody hopped on a pad"))), Times.Once);
            Assert.DoesNotContain(DropGameType.Platform, _registry.GetActiveSessionTypes());
        }

        [Fact]
        public async Task SecondStart_IsQueued_AndStartsAfterTheRoundEnds()
        {
            using var service = CreateService();
            await service.JoinAsync(Viewer("1", "Alice"), null);

            var queued = await service.StartSessionAsync(triggeredBy: "Mod");
            Assert.True(queued.IsQueued);
            Assert.Equal(1, service.GetQueuedSessionCount());

            await service.CloseJoiningAsync();
            await service.RoundTask;
            for (var i = 0; i < 50 && service.GetCurrentSession() == null; i++) await Task.Delay(20);

            Assert.NotNull(service.GetCurrentSession());
            Assert.Equal(0, service.GetQueuedSessionCount());
            await service.StopSessionAsync("test");
        }

        [Fact]
        public async Task ModsControlRounds_ViewersCannot()
        {
            using var service = CreateService();
            var viewer = Viewer("1", "Alice");
            viewer.Args = ["start"];

            await service.OnCommand(null, viewer);

            Assert.NotNull(service.GetCurrentSession());
            Assert.Equal(1, service.GetCurrentSession()!.TotalDrops);
            await service.StopSessionAsync("test");
        }

        [Fact]
        public async Task OverlayState_ListsPlayersAndPads()
        {
            using var service = CreateService();
            await service.JoinAsync(Viewer("secret-user-id", "Alice"), "4");

            var json = System.Text.Json.JsonSerializer.Serialize(await service.GetOverlayStateAsync());

            Assert.Contains("\"phase\":\"joining\"", json);
            Assert.Contains("\"pad\":4", json);
            Assert.Contains("\"padCount\":5", json);
            Assert.DoesNotContain("secret-user-id", json);
            await service.StopSessionAsync("test");
        }
    }
}
