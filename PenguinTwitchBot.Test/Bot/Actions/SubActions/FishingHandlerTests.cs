using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using System.Collections.Concurrent;
using System.Text.Json;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions
{
    public class FishingHandlerTests
    {
        private static FishingHandler CreateHandler(
            ILogger<FishingHandler> logger,
            IFishingService fishingService,
            IFishingGameplayService gameplayService,
            IWebSocketMessenger webSocket)
        {
            var services = new ServiceCollection();

            var actionManagementService = Substitute.For<IActionManagementService>();
            actionManagementService
                .GetActionsByTriggerTypeAndNameAsync(Arg.Any<TriggerTypes>(), Arg.Any<string>())
                .Returns(_ => Task.FromResult(new List<ActionType>()));
            actionManagementService
                .GetActionsByTriggerTypeAndNameEnabledAsync(Arg.Any<TriggerTypes>(), Arg.Any<string>())
                .Returns(_ => Task.FromResult(new List<ActionType>()));

            services.AddSingleton(actionManagementService);
            services.AddSingleton(Substitute.For<IAction>());

            var provider = services.BuildServiceProvider();
            var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

            return new FishingHandler(logger, fishingService, gameplayService, webSocket, scopeFactory);
        }

        private static (FishingHandler Handler, IActionManagementService ActionManagementService, IAction ActionService) CreateHandlerWithActionMocks(
            ILogger<FishingHandler> logger,
            IFishingService fishingService,
            IFishingGameplayService gameplayService,
            IWebSocketMessenger webSocket)
        {
            var services = new ServiceCollection();

            var actionManagementService = Substitute.For<IActionManagementService>();
            actionManagementService
                .GetActionsByTriggerTypeAndNameAsync(Arg.Any<TriggerTypes>(), Arg.Any<string>())
                .Returns(_ => Task.FromResult(new List<ActionType>()));
            actionManagementService
                .GetActionsByTriggerTypeAndNameEnabledAsync(Arg.Any<TriggerTypes>(), Arg.Any<string>())
                .Returns(_ => Task.FromResult(new List<ActionType>()));

            var actionService = Substitute.For<IAction>();

            services.AddSingleton(actionManagementService);
            services.AddSingleton(actionService);

            var provider = services.BuildServiceProvider();
            var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

            return (new FishingHandler(logger, fishingService, gameplayService, webSocket, scopeFactory), actionManagementService, actionService);
        }

        [Fact]
        public async Task FishingDisabled_ReturnsEarly()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = false });

            var type = new FishingType();
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            await handler.ExecuteAsync(type, variables);

            await gameplayService.DidNotReceive().PerformFishingAttempt(Arg.Any<string>(), Arg.Any<string>());
        }

        [Fact]
        public async Task WrongType_ThrowsException()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();
            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);

            var wrongType = new SendMessageType();
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(wrongType, variables);
            Assert.True(subResult.IsFailure);
        }

        [Fact]
        public async Task MissingUserVariable_ThrowsException()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();
            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);

            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true });

            var type = new FishingType();
            var variables = new ConcurrentDictionary<string, string>();

            var subResult = await handler.ExecuteAsync(type, variables);
            Assert.True(subResult.IsFailure);
        }

        [Fact]
        public async Task MissingUserIdVariable_ThrowsException()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();
            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);

            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true });

            var type = new FishingType();
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser" };

            var subResult = await handler.ExecuteAsync(type, variables);
            Assert.True(subResult.IsFailure);
        }

        [Fact]
        public async Task LineSnap_SendsSnappedMessage()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.LineSnapped,
                    FishCatch = null
                });

            await handler.ExecuteAsync(type, variables);

            await webSocket.Received(1).AddToQueue(WsTopics.Fishing, Arg.Any<string>());
        }

        [Fact]
        public async Task RodSnap_SendsRodSnappedMessage()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.RodSnapped,
                    FishCatch = null
                });

            await handler.ExecuteAsync(type, variables);

            await webSocket.Received(1).AddToQueue(WsTopics.Fishing, Arg.Any<string>());
        }

        [Fact]
        public async Task SuccessfulCatch_SendsCatchMessage()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            var fishCatch = new FishCatch
            {
                FishType = new FishType { Name = "Golden Carp", Rarity = FishRarity.Epic, ImageFileName = "golden_carp.png" },
                Stars = 3,
                Weight = 5.5,
                GoldEarned = 100
            };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.CaughtFish,
                    FishCatch = fishCatch
                });

            await handler.ExecuteAsync(type, variables);

            await webSocket.Received(1).AddToQueue(WsTopics.Fishing, Arg.Any<string>());
        }

        private static FishingAttemptResult CaughtWithExtra(Guid mainId, Guid extraId) => new()
        {
            Outcome = FishingAttemptOutcome.CaughtFish,
            FishCatch = new FishCatch { Id = mainId, FishType = new FishType { Name = "Pike", Rarity = FishRarity.Rare }, Stars = 2, Weight = 6, GoldEarned = 50 },
            EatenFish = new FishType { Name = "Minnow", Rarity = FishRarity.Common },
            ExtraCatch = new FishingAttemptResult
            {
                Outcome = FishingAttemptOutcome.CaughtFish,
                IsExtraCatch = true,
                FishCatch = new FishCatch { Id = extraId, FishType = new FishType { Name = "Trout", Rarity = FishRarity.Common }, Stars = 1, Weight = 2, GoldEarned = 10 }
            }
        };

        [Fact]
        public async Task ExtraCatchAndPredator_RevealBothCatchesAndSetVariables()
        {
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();
            var handler = CreateHandler(Substitute.For<ILogger<FishingHandler>>(), fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });
            gameplayService.PerformFishingAttempt("123", "testuser").Returns(CaughtWithExtra(Guid.NewGuid(), Guid.NewGuid()));
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            await handler.ExecuteAsync(new FishingType { Attempts = 1 }, variables);

            await webSocket.Received(1).AddToQueue(WsTopics.Fishing, Arg.Is<string>(m => m.Contains("\"fishName\":\"Pike\"") && m.Contains("\"eatenFishName\":\"Minnow\"") && m.Contains("\"isExtraCatch\":false")));
            await webSocket.Received(1).AddToQueue(WsTopics.Fishing, Arg.Is<string>(m => m.Contains("\"fishName\":\"Trout\"") && m.Contains("\"isExtraCatch\":true")));
            Assert.Equal("2", variables["fish_catch_count"]);
            Assert.Equal("1", variables["fish_extra_catch_count"]);
            Assert.Equal("60", variables["fish_total_gold"]);
            Assert.Contains("ate a Minnow", variables["fish_summary"]);
        }

        [Theory]
        [InlineData("", "Pike,Trout")]
        [InlineData("DoubleCatch", "Trout")]
        [InlineData("Predator", "Pike")]
        [InlineData("DoubleCatch,Predator", "Pike,Trout")]
        public async Task FishCaughtTrigger_LuckyCastFilter_RunsOnlyForThoseCatches(string filter, string expectedFish)
        {
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var (handler, actionManagement, actionService) = CreateHandlerWithActionMocks(Substitute.For<ILogger<FishingHandler>>(), fishingService, gameplayService, Substitute.For<IWebSocketMessenger>());
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });
            var result = CaughtWithExtra(Guid.NewGuid(), Guid.NewGuid());
            result.FishCatch!.IsExtraCatch = false;
            result.FishCatch.EatenFishTypeId = Guid.NewGuid();
            result.ExtraCatch!.FishCatch!.IsExtraCatch = true;
            gameplayService.PerformFishingAttempt("123", "testuser").Returns(result);
            var config = new FishCatchTriggerConfiguration { LuckyCasts = [.. filter.Split(',', StringSplitOptions.RemoveEmptyEntries)] };
            var action = new ActionType
            {
                Name = "Lucky",
                Triggers = [new() { Name = FishingHandler.FishCatchTriggerName, Type = TriggerTypes.FishCatch, Enabled = true, Configuration = JsonSerializer.Serialize(config) }]
            };
            actionManagement
                .GetActionsByTriggerTypeAndNameEnabledAsync(TriggerTypes.FishCatch, FishingHandler.FishCatchTriggerName)
                .Returns(Task.FromResult(new List<ActionType> { action }));

            await handler.ExecuteAsync(new FishingType { Attempts = 1 }, new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" });

            var caught = actionService.ReceivedCalls()
                .Where(c => c.GetMethodInfo().Name == nameof(IAction.EnqueueAction))
                .Select(c => ((ConcurrentDictionary<string, string>)c.GetArguments()[0]!)["fish_type"]);
            Assert.Equal(expectedFish, string.Join(",", caught));
        }

        [Fact]
        public async Task FishCaughtTrigger_NullFilterLists_MatchAnyCatch()
        {
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var (handler, actionManagement, actionService) = CreateHandlerWithActionMocks(Substitute.For<ILogger<FishingHandler>>(), fishingService, gameplayService, Substitute.For<IWebSocketMessenger>());
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });
            gameplayService.PerformFishingAttempt("123", "testuser").Returns(CaughtWithExtra(Guid.NewGuid(), Guid.NewGuid()));
            var action = new ActionType
            {
                Name = "Any",
                Triggers = [new() { Name = FishingHandler.FishCatchTriggerName, Type = TriggerTypes.FishCatch, Enabled = true, Configuration = """{"FishTypeIds":null,"Categories":null,"Rarities":null,"LuckyCasts":null}""" }]
            };
            actionManagement
                .GetActionsByTriggerTypeAndNameEnabledAsync(TriggerTypes.FishCatch, FishingHandler.FishCatchTriggerName)
                .Returns(Task.FromResult(new List<ActionType> { action }));

            await handler.ExecuteAsync(new FishingType { Attempts = 1 }, new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" });

            await actionService.Received(2).EnqueueAction(Arg.Any<ConcurrentDictionary<string, string>>(), action);
        }

        [Fact]
        public async Task ExtraCatch_WithRegisteredOverlay_RevealsAndSettlesEachCatch()
        {
            var fishingService = Substitute.For<IFishingService>();
            var mainId = Guid.NewGuid();
            var extraId = Guid.NewGuid();
            var gameplayService = new DeferredGameplay(CaughtWithExtra(mainId, extraId));
            var webSocket = Substitute.For<IWebSocketMessenger>();
            webSocket.GetStatusAsync().Returns(new WebSocketMessengerStatus(0, 0, 0,
                [new WebSocketClientStatus(Guid.NewGuid(), "overlay", System.Net.WebSockets.WebSocketState.Open, 0, 0, 0, [WsTopics.Fishing])]));
            var ack = Substitute.For<IFishingOverlayAckService>();
            ack.HasActiveRegisteredOverlay(Arg.Any<TimeSpan?>()).Returns(true);
            ack.WaitForRevealAsync(Arg.Any<Guid>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(true);
            var services = new ServiceCollection();
            var actions = Substitute.For<IActionManagementService>();
            actions.GetActionsByTriggerTypeAndNameEnabledAsync(Arg.Any<TriggerTypes>(), Arg.Any<string>()).Returns(_ => Task.FromResult(new List<ActionType>()));
            actions.GetActionsByTriggerTypeAndNameAsync(Arg.Any<TriggerTypes>(), Arg.Any<string>()).Returns(_ => Task.FromResult(new List<ActionType>()));
            services.AddSingleton(actions);
            services.AddSingleton(Substitute.For<IAction>());
            var handler = new FishingHandler(Substitute.For<ILogger<FishingHandler>>(), fishingService, gameplayService, webSocket,
                services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), overlayAckService: ack);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            await handler.ExecuteAsync(new FishingType { Attempts = 1 }, new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" });

            ack.Received(2).Register(Arg.Any<Guid>());
            await ack.Received(2).WaitForRevealAsync(Arg.Any<Guid>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
            Assert.True(gameplayService.Deferred);
            Assert.Equal([(mainId, 50), (extraId, 10)], gameplayService.Settled);
        }

        private sealed class DeferredGameplay(FishingAttemptResult result) : IFishingGameplayService
        {
            public bool Deferred { get; private set; }
            public List<(Guid, int)> Settled { get; } = [];

            public Task<FishingAttemptResult> PerformFishingAttempt(string userId, string username) => Task.FromResult(result);

            public Task<FishingAttemptResult> PerformFishingAttempt(string userId, string username, bool deferRewards)
            {
                Deferred = deferRewards;
                return Task.FromResult(result);
            }

            public Task<List<FishingPointRewardAwarded>> AwardDeferredCatchRewardsAsync(Guid catchId, string userId, string username, int gold, IReadOnlyList<FishingPointRewardAwarded> plannedPointRewards)
            {
                Settled.Add((catchId, gold));
                return Task.FromResult(new List<FishingPointRewardAwarded>());
            }
        }

        [Fact]
        public async Task GameplayException_ReturnsFailureResult()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            gameplayService.When(x => x.PerformFishingAttempt("123", "testuser"))
                .Do(_ => throw new InvalidOperationException("Database error"));

            var subResult = await handler.ExecuteAsync(type, variables);
            Assert.True(subResult.IsFailure);
        }

        [Fact]
        public async Task MultipleAttempts_SendsMultipleMessages()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var type = new FishingType { Attempts = 3 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.CaughtFish,
                    FishCatch = new FishCatch
                    {
                        FishType = new FishType { Name = "Trout", Rarity = FishRarity.Common, ImageFileName = "trout.png" },
                        Stars = 1,
                        Weight = 1.0,
                        GoldEarned = 10
                    }
                });

            await handler.ExecuteAsync(type, variables);

            await webSocket.Received(3).AddToQueue(WsTopics.Fishing, Arg.Any<string>());
        }

        [Fact]
        public async Task ReelJam_SendsReelJammedMessage()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.ReelJammed,
                    FishCatch = null
                });

            await handler.ExecuteAsync(type, variables);

            await webSocket.Received(1).AddToQueue(WsTopics.Fishing, Arg.Is<string>(msg => msg.Contains("\"reelJammed\":true") && msg.Contains("\"accidentReason\":\"REEL JAMMED\"")));
            Assert.Equal("REEL JAMMED", variables["fish_type"]);
            Assert.Equal("Accident", variables["fish_rarity"]);
        }

        [Fact]
        public async Task TackleBoxLost_SendsTackleBoxLostMessage()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.TackleBoxLost,
                    FishCatch = null
                });

            await handler.ExecuteAsync(type, variables);

            await webSocket.Received(1).AddToQueue(WsTopics.Fishing, Arg.Is<string>(msg => msg.Contains("\"tackleBoxLost\":true") && msg.Contains("\"accidentReason\":\"TACKLE BOX LOST\"")));
            Assert.Equal("TACKLE BOX LOST", variables["fish_type"]);
            Assert.Equal("Accident", variables["fish_rarity"]);
        }

        [Fact]
        public async Task NetBreak_SendsNetBrokenMessage()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var handler = CreateHandler(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.NetBroken,
                    FishCatch = null
                });

            await handler.ExecuteAsync(type, variables);

            await webSocket.Received(1).AddToQueue(WsTopics.Fishing, Arg.Is<string>(msg => msg.Contains("\"netBroken\":true") && msg.Contains("\"accidentReason\":\"NET BROKEN\"")));
            Assert.Equal("NET BROKEN", variables["fish_type"]);
            Assert.Equal("Accident", variables["fish_rarity"]);
        }

        [Fact]
        public void SupportedType_IsFishing()
        {
            var handler = CreateHandler(
                Substitute.For<ILogger<FishingHandler>>(),
                Substitute.For<IFishingService>(),
                Substitute.For<IFishingGameplayService>(),
                Substitute.For<IWebSocketMessenger>());

            Assert.Equal(SubActionTypes.Fishing, handler.SupportedType);
        }

        [Fact]
        public async Task Accident_FiresAccidentTrigger_WithVariablesAndConfiguration()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var (handler, actionManagement, actionService) = CreateHandlerWithActionMocks(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var config = new FishingAccidentTriggerConfiguration
            {
                AccidentTypes = new List<FishingAttemptOutcome> { FishingAttemptOutcome.RodSnapped }
            };

            var action = new ActionType
            {
                Name = "OnRodSnappedAction",
                Triggers = new List<TriggerType>
                {
                    new()
                    {
                        Name = FishingHandler.FishingAccidentTriggerName,
                        Type = TriggerTypes.FishingAccident,
                        Enabled = true,
                        Configuration = JsonSerializer.Serialize(config)
                    }
                }
            };

            actionManagement
                .GetActionsByTriggerTypeAndNameEnabledAsync(TriggerTypes.FishingAccident, FishingHandler.FishingAccidentTriggerName)
                .Returns(Task.FromResult(new List<ActionType> { action }));

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            var snapEvent = new FishingSnapEvent
            {
                SnapType = "Rod",
                TotalGoldLost = 250
            };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.RodSnapped,
                    SnapEvent = snapEvent
                });

            await handler.ExecuteAsync(type, variables);

            await actionService.Received(1).EnqueueAction(
                Arg.Is<ConcurrentDictionary<string, string>>(v =>
                    v["accident_type"] == "RodSnapped" &&
                    v["accident_reason"] == "ROD SNAPPED" &&
                    v["accident_gear"] == "Rod" &&
                    v["accident_gold_lost"] == "250"),
                action);
        }

        [Fact]
        public async Task Accident_DoesNotFireAccidentTrigger_WhenOutcomeDoesNotMatchConfiguration()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var (handler, actionManagement, actionService) = CreateHandlerWithActionMocks(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var config = new FishingAccidentTriggerConfiguration
            {
                AccidentTypes = new List<FishingAttemptOutcome> { FishingAttemptOutcome.NetBroken }
            };

            var action = new ActionType
            {
                Name = "OnNetBrokenAction",
                Triggers = new List<TriggerType>
                {
                    new()
                    {
                        Name = FishingHandler.FishingAccidentTriggerName,
                        Type = TriggerTypes.FishingAccident,
                        Enabled = true,
                        Configuration = JsonSerializer.Serialize(config)
                    }
                }
            };

            actionManagement
                .GetActionsByTriggerTypeAndNameEnabledAsync(TriggerTypes.FishingAccident, FishingHandler.FishingAccidentTriggerName)
                .Returns(Task.FromResult(new List<ActionType> { action }));

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.RodSnapped,
                    SnapEvent = new FishingSnapEvent { SnapType = "Rod" }
                });

            await handler.ExecuteAsync(type, variables);

            await actionService.DidNotReceive().EnqueueAction(Arg.Any<ConcurrentDictionary<string, string>>(), Arg.Any<ActionType>());
        }

        [Fact]
        public async Task DurabilityBroken_FiresItemBrokenTrigger_WithVariablesAndConfiguration()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var (handler, actionManagement, actionService) = CreateHandlerWithActionMocks(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var config = new FishingItemBrokenTriggerConfiguration
            {
                EquipmentSlots = new List<string> { nameof(EquipmentSlot.Rod) }
            };

            var action = new ActionType
            {
                Name = "OnRodBrokenAction",
                Triggers = new List<TriggerType>
                {
                    new()
                    {
                        Name = FishingHandler.FishingItemBrokenTriggerName,
                        Type = TriggerTypes.FishingItemBroken,
                        Enabled = true,
                        Configuration = JsonSerializer.Serialize(config)
                    }
                }
            };

            actionManagement
                .GetActionsByTriggerTypeAndNameEnabledAsync(TriggerTypes.FishingItemBroken, FishingHandler.FishingItemBrokenTriggerName)
                .Returns(Task.FromResult(new List<ActionType> { action }));

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            var brokenItem = new FishingBrokenItemInfo
            {
                UserBoostId = Guid.CreateVersion7(),
                ShopItemId = Guid.CreateVersion7(),
                ItemName = "Fiberglass Rod",
                EquipmentSlot = EquipmentSlot.Rod,
                ItemCost = 200,
                WasReplaced = false
            };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.CaughtFish,
                    FishCatch = new FishCatch
                    {
                        FishType = new FishType { Name = "Bass", Rarity = FishRarity.Common },
                        Weight = 2.0,
                        GoldEarned = 10
                    },
                    BrokenItems = new List<FishingBrokenItemInfo> { brokenItem }
                });

            await handler.ExecuteAsync(type, variables);

            await actionService.Received(1).EnqueueAction(
                Arg.Is<ConcurrentDictionary<string, string>>(v =>
                    v["broken_item_name"] == "Fiberglass Rod" &&
                    v["broken_item_slot"] == "Rod" &&
                    v["broken_item_cost"] == "200" &&
                    v["broken_item_replaced"] == "false" &&
                    v["broken_items_count"] == "1"),
                action);
        }

        [Fact]
        public async Task DurabilityBroken_DoesNotFireItemBrokenTrigger_WhenSlotDoesNotMatchConfiguration()
        {
            var logger = Substitute.For<ILogger<FishingHandler>>();
            var fishingService = Substitute.For<IFishingService>();
            var gameplayService = Substitute.For<IFishingGameplayService>();
            var webSocket = Substitute.For<IWebSocketMessenger>();

            var (handler, actionManagement, actionService) = CreateHandlerWithActionMocks(logger, fishingService, gameplayService, webSocket);
            fishingService.GetSettings().Returns(new FishingSettings { Enabled = true, DisplayDurationMs = 100 });

            var config = new FishingItemBrokenTriggerConfiguration
            {
                EquipmentSlots = new List<string> { nameof(EquipmentSlot.Net) }
            };

            var action = new ActionType
            {
                Name = "OnNetBrokenAction",
                Triggers = new List<TriggerType>
                {
                    new()
                    {
                        Name = FishingHandler.FishingItemBrokenTriggerName,
                        Type = TriggerTypes.FishingItemBroken,
                        Enabled = true,
                        Configuration = JsonSerializer.Serialize(config)
                    }
                }
            };

            actionManagement
                .GetActionsByTriggerTypeAndNameEnabledAsync(TriggerTypes.FishingItemBroken, FishingHandler.FishingItemBrokenTriggerName)
                .Returns(Task.FromResult(new List<ActionType> { action }));

            var type = new FishingType { Attempts = 1 };
            var variables = new ConcurrentDictionary<string, string> { ["user"] = "testuser", ["userid"] = "123" };

            var brokenItem = new FishingBrokenItemInfo
            {
                UserBoostId = Guid.CreateVersion7(),
                ShopItemId = Guid.CreateVersion7(),
                ItemName = "Fiberglass Rod",
                EquipmentSlot = EquipmentSlot.Rod,
                ItemCost = 200,
                WasReplaced = false
            };

            gameplayService.PerformFishingAttempt("123", "testuser").Returns(
                new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.CaughtFish,
                    FishCatch = new FishCatch
                    {
                        FishType = new FishType { Name = "Bass", Rarity = FishRarity.Common },
                        Weight = 2.0,
                        GoldEarned = 10
                    },
                    BrokenItems = new List<FishingBrokenItemInfo> { brokenItem }
                });

            await handler.ExecuteAsync(type, variables);

            await actionService.DidNotReceive().EnqueueAction(Arg.Any<ConcurrentDictionary<string, string>>(), Arg.Any<ActionType>());
        }
    }
}
