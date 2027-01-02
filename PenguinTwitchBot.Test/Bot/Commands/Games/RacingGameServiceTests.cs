using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Commands.Games.Records;
using PenguinTwitchBot.Bot.Commands.Games.Racing;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Services.Chat;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Bot.Models;
using PenguinTwitchBot.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Services;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Games
{
    public class RacingGameServiceTests
    {
        private readonly Mock<IServiceBackbone> _serviceBackbone = new();
        private readonly Mock<ICommandHandler> _commandHandler = new();
        private readonly Mock<IDefaultCommandTriggerService> _defaultCommandTriggerService = new();
        private readonly Mock<IServiceScopeFactory> _scopeFactory = new();
        private readonly Mock<IEmoteService> _emoteService = new();
        private readonly Mock<IWebSocketMessenger> _webSocketMessenger = new();
        private readonly Mock<IPenguinDispatcher> _dispatcher = new();
        private readonly Mock<IDropGamesSettingsService> _settingsService = new();
        private readonly Mock<IDropRegistry> _dropRegistry = new();
        private readonly Mock<IChatColorService> _chatColorService = new();

        private readonly Mock<IGameScoreService> _scores = new();

        private readonly DropGamesSettings _settings;

        public RacingGameServiceTests()
        {
            _settings = new DropGamesSettings
            {
                Racing = new RacingGameSettings
                {
                    GameEnabled = true,
                    LobbyDurationSeconds = 60,
                    TotalLaps = 2,
                    TrackType = RacingTrackType.Perimeter,
                    WinPointsFirst = 25,
                    WinPointsSecond = 18,
                    WinPointsThird = 15,
                    ParticipationPoints = 2,
                    AnnounceSessionStatusInChat = true
                },
                Themes = DropGameTheme.CreateDefaultSeasonalThemes()
            };

            _settingsService.Setup(x => x.GetSettingsAsync()).ReturnsAsync(_settings);
            _dropRegistry.Setup(x => x.GetActiveSessionTypes()).Returns([]);
            _chatColorService.Setup(x => x.GetOrAssignColor(It.IsAny<string>(), It.IsAny<string>())).Returns("#FF0055");
        }

        private RacingGameService CreateService()
        {
            return new RacingGameService(
                _serviceBackbone.Object,
                _commandHandler.Object,
                _defaultCommandTriggerService.Object,
                _scopeFactory.Object,
                _emoteService.Object,
                _webSocketMessenger.Object,
                _dispatcher.Object,
                _settingsService.Object,
                _dropRegistry.Object,
                NullLogger<RacingGameService>.Instance,
                _chatColorService.Object,
                gameScoreService: _scores.Object);
        }

        private List<GameScoreEntry> RecordedScores() => [.. _scores.Invocations.Select(x => (GameScoreEntry)x.Arguments[0]!)];

        [Fact]
        public async Task StartRaceLobbyAsync_OpensLobby_And_BroadcastsStart()
        {
            using var service = CreateService();

            var session = await service.StartRaceLobbyAsync(60, triggeredBy: "Streamer");

            Assert.NotNull(session);
            Assert.True(session.IsActive);
            Assert.Equal("racing", session.GameType);
            Assert.Equal(60, session.TotalDurationSeconds);

            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json => json.Contains("race_lobby_start") && json.Contains("Perimeter"))),
                Times.Once);

            _dropRegistry.Verify(x => x.SetSessionActive(DropGameType.Racing, true), Times.Once);
        }

        [Fact]
        public async Task TriggerJoinRaceAsync_RegistersRacer_And_EmitsGridUpdate()
        {
            using var service = CreateService();

            await service.StartRaceLobbyAsync(60, triggeredBy: "Streamer");

            var eventArgs = new CommandEventArgs
            {
                Name = "speedy",
                DisplayName = "SpeedyRacer",
                UserId = "12345",
                Command = "race",
                Arg = "PogChamp"
            };

            var token = await service.TriggerJoinRaceAsync(eventArgs, "PogChamp");

            Assert.False(string.IsNullOrWhiteSpace(token));
            _dropRegistry.Verify(x => x.RegisterDrop(It.Is<PendingDropRecord>(r =>
                r.DropToken == token &&
                r.DisplayName == "SpeedyRacer" &&
                r.GameType == DropGameType.Racing)),
                Times.Once);

            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json => json.Contains("race_grid_update") && json.Contains("SpeedyRacer"))),
                Times.Once);
        }

        [Fact]
        public async Task TriggerSoloTimeTrialAsync_DispatchesHotLap_WithoutWaitingForLobby()
        {
            using var service = CreateService();

            var eventArgs = new CommandEventArgs
            {
                Name = "ghost",
                DisplayName = "GhostDriver",
                UserId = "67890",
                Command = "timetrial",
                Arg = "LUL"
            };

            var token = await service.TriggerSoloTimeTrialAsync(eventArgs, "LUL");

            Assert.False(string.IsNullOrWhiteSpace(token));

            _dropRegistry.Verify(x => x.RegisterDrop(It.Is<PendingDropRecord>(r =>
                r.DropToken == token &&
                r.RacingMode == "TimeTrial")),
                Times.Once);

            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json => json.Contains("timetrial_start") && json.Contains("GhostDriver"))),
                Times.Once);
        }

        [Fact]
        public async Task ProcessCompletionAsync_ForFirstPlace_TriggersWinEventWithScore()
        {
            using var service = CreateService();

            var record = new PendingDropRecord
            {
                DropToken = "race_token_1",
                GameType = DropGameType.Racing,
                Username = "champion",
                DisplayName = "ChampionDriver",
                UserId = "999",
                EventArgs = new CommandEventArgs { Command = "race", Name = "champion", DisplayName = "ChampionDriver" },
                Theme = _settings.Themes[0],
                CreatedAtUtc = DateTime.UtcNow,
                EarliestCompletionUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5),
                RacePlacement = 1,
                LapTimeSeconds = 22.45,
                WreckCount = 0,
                RacingMode = "GrandPrix"
            };

            await service.ProcessCompletionAsync(record);

            _defaultCommandTriggerService.Verify(x => x.TriggerDefaultCommandEventAsync(
                "race",
                DefaultCommandEventTypes.RacingWin,
                record.EventArgs,
                It.Is<Dictionary<string, string>>(dict => dict["Placement"] == "1" && dict["Score"] == "25" && dict["PointsAwarded"] == "25")),
                Times.Once);

            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(msg => msg.Contains("1ST PLACE") && msg.Contains("ChampionDriver"))),
                Times.Once);
        }

        [Fact]
        public async Task StopSessionAsync_ClosesSession_And_BroadcastsEnd()
        {
            using var service = CreateService();

            await service.StartRaceLobbyAsync(60, triggeredBy: "Streamer");

            var result = await service.StopSessionAsync(triggeredBy: "Streamer");

            Assert.NotNull(result);
            Assert.False(result.IsActive);

            _dropRegistry.Verify(x => x.SetSessionActive(DropGameType.Racing, false), Times.Once);

            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json => json.Contains("race_end"))),
                Times.Once);
        }

        [Fact]
        public async Task AddTestRacersAsync_PopulatesMultipleRacers_And_EmitsGridUpdate()
        {
            using var service = CreateService();

            var added = await service.AddTestRacersAsync(8, "TestEmote", autoLaunch: false);

            Assert.Equal(8, added);
            _dropRegistry.Verify(x => x.RegisterDrop(It.IsAny<PendingDropRecord>()), Times.Exactly(8));
            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json => json.Contains("race_grid_update"))),
                Times.Once);
        }

        [Fact]
        public async Task MultiHeatTournament_SplitsRacers_And_LaunchesHeat1()
        {
            _settings.Racing.MaxRacersPerHeat = 6;
            using var service = CreateService();

            // Add 14 racers (exceeds max 6, so splits into multiple heats)
            await service.AddTestRacersAsync(14, "TestEmote", autoLaunch: true);

            // Verify Heat 1 was dispatched with heat title
            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json => json.Contains("race_start") && json.Contains("Heat 1 of") && json.Contains("\"advanceCount\":2") && json.Contains("\"leaderboardPosition\":\"TopCenter\""))),
                Times.Once);
        }

        [Fact]
        public async Task MultiHeatTournament_FullLifecycle_TracksFinalCompletion()
        {
            _settings.Racing.MaxRacersPerHeat = 4;
            var registeredDrops = new Dictionary<string, PendingDropRecord>();
            _dropRegistry.Setup(x => x.RegisterDrop(It.IsAny<PendingDropRecord>()))
                .Callback<PendingDropRecord>(r => registeredDrops[r.DropToken] = r);

            using var service = CreateService();

            // Capture dispatched WS payloads to get drop tokens
            var dispatchedStarts = new List<string>();
            _webSocketMessenger.Setup(x => x.AddToQueue(WsTopics.Racing, It.IsAny<string>()))
                .Callback<string, string>((topic, payload) =>
                {
                    if (payload.Contains("race_start"))
                    {
                        dispatchedStarts.Add(payload);
                    }
                });

            await service.AddTestRacersAsync(8, "TestEmote", autoLaunch: true);

            // Verify Heat 1 dispatched
            Assert.Single(dispatchedStarts);
            var heat1Json = JsonDocument.Parse(dispatchedStarts[0]);
            var heat1Racers = heat1Json.RootElement.GetProperty("racers").EnumerateArray().ToList();
            Assert.Equal(4, heat1Racers.Count);

            // Complete Heat 1
            for (int i = 0; i < heat1Racers.Count; i++)
            {
                var token = heat1Racers[i].GetProperty("dropToken").GetString()!;
                Assert.True(registeredDrops.TryGetValue(token, out var record));
                record.RacePlacement = i + 1;
                record.LapTimeSeconds = 12.0 + i;
                await service.ProcessCompletionAsync(record);
            }

            // Verify Heat 1 completion message sent to chat
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(msg => msg.Contains("Heat 1/2 Complete"))),
                Times.Once);

            // A racer knocked out in a heat gets the participation score through Racing End
            _defaultCommandTriggerService.Verify(x => x.TriggerDefaultCommandEventAsync(
                "race",
                DefaultCommandEventTypes.RacingEnd,
                It.IsAny<CommandEventArgs>(),
                It.Is<Dictionary<string, string>>(dict => dict["Placement"] == "4" && dict["Score"] == "2" && dict["HeatEliminated"] == "True")),
                Times.Once);

            // Only racers who are out are recorded; the ones who advance wait for the final.
            var recorded = RecordedScores();
            Assert.Equal(2, recorded.Count);
            Assert.All(recorded, x => Assert.Equal((2, (int?)null, false, true), (x.Score, x.Placement, x.IsWin, x.Player.IsTest)));
            Assert.Single(recorded.Select(x => x.RoundId).Distinct());
        }

        [Fact]
        public async Task ChampionshipFinal_WhenAllRacersComplete_AnnouncesResultsInChat()
        {
            _settings.Racing.MaxRacersPerHeat = 2;
            var registeredDrops = new Dictionary<string, PendingDropRecord>();
            _dropRegistry.Setup(x => x.RegisterDrop(It.IsAny<PendingDropRecord>()))
                .Callback<PendingDropRecord>(r => registeredDrops[r.DropToken] = r);

            using var service = CreateService();

            // Add 2 racers (single race final)
            await service.AddTestRacersAsync(2, "TestEmote", autoLaunch: true);

            var racers = registeredDrops.Values.ToList();
            Assert.Equal(2, racers.Count);

            racers[0].RacePlacement = 1;
            racers[0].LapTimeSeconds = 14.25;
            await service.ProcessCompletionAsync(racers[0]);

            racers[1].RacePlacement = 2;
            racers[1].LapTimeSeconds = 15.10;
            await service.ProcessCompletionAsync(racers[1]);

            // Verify Race Complete announcement was dispatched to chat with podium results
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(msg => msg.Contains("Race Complete! Results:") && msg.Contains("🥇 1st:") && msg.Contains("🥈 2nd:"))),
                Times.Once);

            // Verify RacingComplete match event was dispatched
            _defaultCommandTriggerService.Verify(x => x.TriggerDefaultCommandEventAsync(
                "race",
                DefaultCommandEventTypes.RacingComplete,
                It.IsAny<CommandEventArgs>(),
                It.Is<Dictionary<string, string>>(dict =>
                    dict["Winner"] == racers[0].DisplayName &&
                    dict["First"] == racers[0].DisplayName &&
                    dict["Second"] == racers[1].DisplayName &&
                    dict["RacerCount"] == "2")),
                Times.Once);

            var recorded = RecordedScores();
            Assert.Equal([1, 2], recorded.Select(x => x.Placement));
            Assert.Equal([true, false], recorded.Select(x => x.IsWin));
            Assert.NotNull(Assert.Single(recorded.Select(x => x.RoundId).Distinct()));
        }

        [Fact]
        public async Task TournamentChampionshipFinal_WhenFinalistsComplete_AnnouncesChampionshipFinalComplete()
        {
            using var service = CreateService();

            var racer1 = new PendingDropRecord
            {
                DropToken = "finalist-token-1",
                DisplayName = "AlphaSpeed",
                Username = "alphaspeed",
                UserId = "user-1",
                Theme = _settings.Themes[0],
                GameType = DropGameType.Racing,
                EventArgs = new CommandEventArgs { Command = "race", Name = "alphaspeed", DisplayName = "AlphaSpeed" },
                CreatedAtUtc = DateTime.UtcNow,
                EarliestCompletionUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5)
            };
            var racer2 = new PendingDropRecord
            {
                DropToken = "finalist-token-2",
                DisplayName = "BetaDrift",
                Username = "betadrift",
                UserId = "user-2",
                Theme = _settings.Themes[0],
                GameType = DropGameType.Racing,
                EventArgs = new CommandEventArgs { Command = "race", Name = "betadrift", DisplayName = "BetaDrift" },
                CreatedAtUtc = DateTime.UtcNow,
                EarliestCompletionUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5)
            };

            // Setup active tournament in Championship Final phase
            var tournament = new RacingGameService.RacingTournamentState
            {
                IsChampionshipFinal = true,
                FinalFinishedTokens = [racer1.DropToken, racer2.DropToken],
                AdvancePerHeat = 1
            };

            // Set private _activeTournament via reflection for exact test isolation
            var tournamentField = typeof(RacingGameService).GetField("_activeTournament", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            tournamentField.SetValue(service, tournament);

            racer1.RacePlacement = 1;
            racer1.LapTimeSeconds = 13.50;
            await service.ProcessCompletionAsync(racer1);

            racer2.RacePlacement = 2;
            racer2.LapTimeSeconds = 14.10;
            await service.ProcessCompletionAsync(racer2);

            // Verify Championship Final Complete message was sent to chat
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(msg => msg.Contains("Championship Final Complete! Results:") &&
                                     msg.Contains("AlphaSpeed") &&
                                     msg.Contains("BetaDrift"))),
                Times.Once);
        }

        [Fact]
        public async Task DerbyChampionshipFinal_WhenFinalistsComplete_AnnouncesDerbyFinalCompleteWithKnockouts()
        {
            _settings.Racing.DefaultGameMode = RacingGameMode.DestructionDerby;
            using var service = CreateService();

            var modeField = typeof(RacingGameService).GetField("_currentSessionGameMode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            modeField.SetValue(service, RacingGameMode.DestructionDerby);

            var racer1 = new PendingDropRecord
            {
                DropToken = "derby-finalist-1",
                DisplayName = "CrusherPenguin",
                Username = "crusherpenguin",
                UserId = "user-1",
                Theme = _settings.Themes[0],
                GameType = DropGameType.Racing,
                EventArgs = new CommandEventArgs { Command = "race", Name = "crusherpenguin", DisplayName = "CrusherPenguin" },
                CreatedAtUtc = DateTime.UtcNow,
                EarliestCompletionUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5),
                KnockoutCount = 3,
                IsTotaled = false
            };
            var racer2 = new PendingDropRecord
            {
                DropToken = "derby-finalist-2",
                DisplayName = "WreckedKart",
                Username = "wreckedkart",
                UserId = "user-2",
                Theme = _settings.Themes[0],
                GameType = DropGameType.Racing,
                EventArgs = new CommandEventArgs { Command = "race", Name = "wreckedkart", DisplayName = "WreckedKart" },
                CreatedAtUtc = DateTime.UtcNow,
                EarliestCompletionUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5),
                KnockoutCount = 1,
                IsTotaled = true
            };

            var tournament = new RacingGameService.RacingTournamentState
            {
                IsChampionshipFinal = true,
                FinalFinishedTokens = [racer1.DropToken, racer2.DropToken],
                AdvancePerHeat = 1
            };

            var tournamentField = typeof(RacingGameService).GetField("_activeTournament", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            tournamentField.SetValue(service, tournament);

            racer1.RacePlacement = 1;
            await service.ProcessCompletionAsync(racer1);

            racer2.RacePlacement = 2;
            await service.ProcessCompletionAsync(racer2);

            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(msg => msg.Contains("Demolition Championship Final Complete! Results:") &&
                                     msg.Contains("CrusherPenguin (3 KOs)") &&
                                     msg.Contains("WreckedKart (1 KO)"))),
                Times.Once);
        }

        [Fact]
        public void GeneratedRacingSounds_ExistAndPassAudioValidation()
        {
            var files = new[]
            {
                "racing_start.wav",
                "racing_countdown.wav",
                "racing_end.wav",
                "racing_engine.wav",
                "racing_screech.wav",
                "racing_crash.wav",
                "racing_boost.wav",
                "racing_win.wav"
            };

            var baseDir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(baseDir) && !Directory.Exists(Path.Combine(baseDir, "PenguinTwitchBot", "wwwroot", "media")))
            {
                var parent = Directory.GetParent(baseDir);
                if (parent == null) break;
                baseDir = parent.FullName;
            }

            var mediaDir = Path.Combine(baseDir, "PenguinTwitchBot", "wwwroot", "media");
            Assert.True(Directory.Exists(mediaDir), $"Media directory not found at {mediaDir}");

            foreach (var file in files)
            {
                var path = Path.Combine(mediaDir, file);
                Assert.True(File.Exists(path), $"Missing generated racing sound: {file}");
                var bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 1000, $"File {file} too small: {bytes.Length} bytes");
                Assert.True(MediaUploadService.ValidateAudioSignature(bytes, ".wav"), $"Invalid WAV signature for {file}");
            }
        }

        [Fact]
        public void RacingSettings_DefaultSounds_AreConfiguredToRacingWavFiles()
        {
            var rSettings = new RacingGameSettings();

            Assert.Equal("/media/racing_start.wav", rSettings.StartSound.AudioFile);
            Assert.Equal("/media/racing_countdown.wav", rSettings.CountdownSound.AudioFile);
            Assert.Equal("/media/racing_end.wav", rSettings.EndSound.AudioFile);
            Assert.Equal("/media/racing_engine.wav", rSettings.EngineSound.AudioFile);
            Assert.Equal("/media/racing_screech.wav", rSettings.ScreechSound.AudioFile);
            Assert.Equal("/media/racing_crash.wav", rSettings.CrashSound.AudioFile);
            Assert.Equal("/media/racing_boost.wav", rSettings.BoostSound.AudioFile);
            Assert.Equal("/media/racing_win.wav", rSettings.WinSound.AudioFile);

            var webRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "PenguinTwitchBot", "wwwroot"));
            var mediaService = new MediaUploadService(webRoot, NullLogger<MediaUploadService>.Instance);

            var theme = new DropGameTheme();
            var bundle = DropGameMediaResolver.ResolveRacingSoundBundle(rSettings, theme, mediaService);

            Assert.NotNull(bundle.RacingStart);
            Assert.Equal("/media/racing_start.wav", bundle.RacingStart.Url);
            Assert.NotNull(bundle.RacingCountdown);
            Assert.Equal("/media/racing_countdown.wav", bundle.RacingCountdown.Url);
            Assert.NotNull(bundle.RacingEnd);
            Assert.Equal("/media/racing_end.wav", bundle.RacingEnd.Url);
            Assert.NotNull(bundle.RacingEngine);
            Assert.Equal("/media/racing_engine.wav", bundle.RacingEngine.Url);
            Assert.NotNull(bundle.RacingScreech);
            Assert.Equal("/media/racing_screech.wav", bundle.RacingScreech.Url);
            Assert.NotNull(bundle.RacingCrash);
            Assert.Equal("/media/racing_crash.wav", bundle.RacingCrash.Url);
            Assert.NotNull(bundle.RacingBoost);
            Assert.Equal("/media/racing_boost.wav", bundle.RacingBoost.Url);
            Assert.NotNull(bundle.RacingWin);
            Assert.Equal("/media/racing_win.wav", bundle.RacingWin.Url);
        }

        [Fact]
        public void RacingMessageSettings_Format_ReplacesAllPlaceholders()
        {
            var tpl = "Welcome {user}! Heat {heat} has {count} racers. Winner gets {points}pts in {time}s ({wrecks} wrecks).";
            var replacements = new Dictionary<string, string>
            {
                ["user"] = "SpeedyPenguin",
                ["heat"] = "Final",
                ["count"] = "8",
                ["points"] = "25",
                ["time"] = "14.20",
                ["wrecks"] = "1"
            };

            var formatted = RacingMessageSettings.Format(tpl, "Fallback", replacements);
            Assert.Equal("Welcome SpeedyPenguin! Heat Final has 8 racers. Winner gets 25pts in 14.20s (1 wrecks).", formatted);

            // Empty string suppresses message
            var empty = RacingMessageSettings.Format("", "Fallback", replacements);
            Assert.Equal(string.Empty, empty);

            // Null template falls back
            var fallback = RacingMessageSettings.Format(null, "Fallback", replacements);
            Assert.Equal("Fallback", fallback);

            // Normalize preserves empty string and trims, while replacing null with defaults
            var normalized = RacingMessageSettings.Normalize(new RacingMessageSettings
            {
                SessionStart = "",
                SessionEnd = "   ",
                RaceStart = null!
            });
            Assert.Equal("", normalized.SessionStart);
            Assert.Equal("", normalized.SessionEnd);
            Assert.Equal(RacingMessageSettings.DefaultRaceStart, normalized.RaceStart);
        }

        [Fact]
        public async Task RacingGameService_EmptySessionStart_SuppressesChatAnnouncement()
        {
            _settings.Racing.Messages.SessionStart = "";

            using var service = CreateService();
            await service.StartRaceLobbyAsync(45, null, "Tester");

            // Because SessionStart was empty string, SendChatMessage should not have been called
            _serviceBackbone.Verify(x => x.SendChatMessage(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task RacingGameService_DispatchesCustomizedChatMessages()
        {
            _settings.Racing.Messages.SessionStart = "Custom Start: {duration}s lobby for {mode}!";
            _settings.Racing.Messages.ChampionshipFinalStart = "Custom Green Flag: {count} cars!";
            _settings.Racing.Messages.RaceWin = "Custom Winner: {user} won +{points} in {time}s!";

            using var service = CreateService();

            // 1. Lobby message check
            await service.StartRaceLobbyAsync(45, null, "Tester");
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(msg => msg == "Custom Start: 45s lobby for GrandPrix!")),
                Times.Once);

            // 2. Race start green flag check
            await service.AddTestRacersAsync(4, "TestEmote", autoLaunch: true);
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(msg => msg == "Custom Green Flag: 4 cars!")),
                Times.Once);

            // 3. Race win check
            var winnerRecord = new PendingDropRecord
            {
                DropToken = Guid.NewGuid().ToString("N"),
                GameType = DropGameType.Racing,
                Username = "TestDriver",
                DisplayName = "TestDriver",
                UserId = "user-1",
                RacePlacement = 1,
                LapTimeSeconds = 12.34,
                Score = 25,
                EventArgs = new CommandEventArgs { Command = "race", DisplayName = "TestDriver", Name = "TestDriver", UserId = "user-1" },
                Theme = new DropGameTheme { Name = "Spring" },
                CreatedAtUtc = DateTime.UtcNow,
                EarliestCompletionUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5)
            };

            await service.ProcessCompletionAsync(winnerRecord);
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(msg => msg == "Custom Winner: TestDriver won +25 in 12.34s!")),
                Times.Once);
        }

        [Fact]
        public async Task TriggerSoloTimeTrialAsync_WhenLobbyOrRaceActive_ReturnsEmptyAndSendsRaceInProgress()
        {
            using var service = CreateService();

            // Open a lobby so session is active
            await service.StartRaceLobbyAsync(60, null, "Host");

            var args = new CommandEventArgs
            {
                Command = "timetrial",
                Name = "LateRacer",
                DisplayName = "LateRacer",
                UserId = "user-late"
            };

            var token = await service.TriggerSoloTimeTrialAsync(args);

            Assert.Equal(string.Empty, token);
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(m => m.Contains("LateRacer") && m.Contains("race is currently in progress"))),
                Times.Once);
            _dropRegistry.Verify(x => x.RegisterDrop(It.IsAny<PendingDropRecord>()), Times.Never);
        }

        [Fact]
        public async Task TriggerJoinRaceAsync_EnforcesMaxLobbyRacers_AndDuplicateUser()
        {
            _settings.Racing.MaxLobbyRacers = 2;
            using var service = CreateService();

            await service.StartRaceLobbyAsync(60, null, "Host");

            var racer1 = new CommandEventArgs { Command = "race", Name = "racer1", DisplayName = "Racer 1", UserId = "user-1" };
            var racer2 = new CommandEventArgs { Command = "race", Name = "racer2", DisplayName = "Racer 2", UserId = "user-2" };
            var racer3 = new CommandEventArgs { Command = "race", Name = "racer3", DisplayName = "Racer 3", UserId = "user-3" };

            var token1 = await service.TriggerJoinRaceAsync(racer1);
            Assert.False(string.IsNullOrEmpty(token1));

            // Duplicate racer1
            var dupToken = await service.TriggerJoinRaceAsync(racer1);
            Assert.Equal(string.Empty, dupToken);

            var token2 = await service.TriggerJoinRaceAsync(racer2);
            Assert.False(string.IsNullOrEmpty(token2));

            // Grid full (MaxLobbyRacers = 2)
            var token3 = await service.TriggerJoinRaceAsync(racer3);
            Assert.Equal(string.Empty, token3);
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(m => m.Contains("Racer 3") && m.Contains("grid is full"))),
                Times.Once);
        }

        [Fact]
        public async Task TriggerJoinRaceAsync_AllowsMoreThanFiftyRacers_ByDefaultWithHeatSystem()
        {
            Assert.Equal(0, _settings.Racing.MaxLobbyRacers);
            using var service = CreateService();

            await service.StartRaceLobbyAsync(60, null, "Host");

            for (int i = 1; i <= 55; i++)
            {
                var racer = new CommandEventArgs
                {
                    Command = "race",
                    Name = $"racer_{i}",
                    DisplayName = $"Racer {i}",
                    UserId = $"user-{i}"
                };
                var token = await service.TriggerJoinRaceAsync(racer);
                Assert.False(string.IsNullOrEmpty(token), $"Racer {i} should receive a valid token beyond legacy 50 cap");
            }

            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(m => m.Contains("grid is full"))),
                Times.Never);
        }

        [Fact]
        public async Task AddTestRacersAsync_WhenGameDisabled_ReturnsZeroWithoutEnabling()
        {
            _settings.Racing.GameEnabled = false;
            using var service = CreateService();

            var added = await service.AddTestRacersAsync(5);

            Assert.Equal(0, added);
            Assert.False(_settings.Racing.GameEnabled);
            _settingsService.Verify(x => x.SaveSettingsAsync(It.IsAny<DropGamesSettings>()), Times.Never);
        }

        [Fact]
        public async Task StopSessionAsync_WhenRaceRunningWithoutTimedSession_BroadcastsRaceEnd()
        {
            using var service = CreateService();

            // 1. Start lobby and populate racers
            await service.StartRaceLobbyAsync(60, null, "Host");
            await service.AddTestRacersAsync(4, "test", autoLaunch: false);

            // 2. Launch race immediately, exchanging/clearing the timed lobby session
            await service.LaunchRaceNowAsync("Host");

            // 3. Stop session while race is running without an active timed session
            var dto = await service.StopSessionAsync("Dashboard");

            Assert.NotNull(dto);
            Assert.False(dto.IsActive);
            Assert.Equal("racing", dto.GameType);

            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json => json.Contains("race_end"))),
                Times.Once);

            _dropRegistry.Verify(x => x.SetSessionActive(DropGameType.Racing, false), Times.AtLeastOnce);
        }

        [Fact]
        public async Task TriggerJoinRaceAsync_RejectsJoinIfLobbyClosedDuringThemeResolution()
        {
            using var service = CreateService();

            // Open lobby
            await service.StartRaceLobbyAsync(60, null, "Host");

            // When emote resolution runs, simulate lobby being stopped concurrently
            _emoteService.Setup(x => x.ResolveEmoteUrlAsync(It.IsAny<string>()))
                .Callback(() =>
                {
                    service.StopSessionAsync("Dashboard").GetAwaiter().GetResult();
                })
                .ReturnsAsync((string?)null);

            var racer = new CommandEventArgs { Command = "race", Name = "latecomer", DisplayName = "LateComer", UserId = "user-late" };
            var token = await service.TriggerJoinRaceAsync(racer, "custom_emote");

            Assert.Equal(string.Empty, token);
            _serviceBackbone.Verify(x => x.SendChatMessage(
                It.Is<string>(m => m.Contains("LateComer") && m.Contains("no race lobby is open"))),
                Times.Once);
        }

        [Fact]
        public async Task StartRaceLobbyAsync_DestructionDerby_BroadcastsDerbySettings()
        {
            _settings.Racing.EnableVehicleDamage = true;
            _settings.Racing.EnableItemPickups = true;
            _settings.Racing.StartingHealth = 120;
            _settings.Racing.RamDamageMultiplier = 1.5;
            _settings.Racing.DerbyKnockoutPoints = 75;

            using var service = CreateService();

            var session = await service.StartRaceLobbyAsync(
                lobbyDurationSeconds: 45,
                gameModeOverride: RacingGameMode.DestructionDerby,
                trackTypeOverride: RacingTrackType.DerbyBowl,
                triggeredBy: "DerbyHost");

            Assert.NotNull(session);
            Assert.True(session.IsActive);
            Assert.Equal(45, session.TotalDurationSeconds);

            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json =>
                    json.Contains("race_lobby_start") &&
                    json.Contains("DestructionDerby") &&
                    json.Contains("DerbyBowl") &&
                    json.Contains("\"enableVehicleDamage\":true") &&
                    json.Contains("\"enableItemPickups\":true") &&
                    json.Contains("\"startingHealth\":120") &&
                    json.Contains("\"ramDamageMultiplier\":1.5") &&
                    json.Contains("\"derbyKnockoutPoints\":75"))),
                Times.Once);
        }

        [Fact]
        public async Task ProcessCompletionAsync_WithKnockouts_AddsBonusToScoreAndFiresDerbyTrigger()
        {
            _settings.Racing.WinPointsFirst = 25;
            _settings.Racing.DerbyKnockoutPoints = 50;

            using var service = CreateService();

            var eventArgs = new CommandEventArgs
            {
                Command = "race",
                Name = "demolition_king",
                DisplayName = "DemolitionKing",
                UserId = "user-derby-1"
            };

            var record = new PendingDropRecord
            {
                DropToken = "token-derby-win",
                GameType = DropGameType.Racing,
                UserId = "user-derby-1",
                Username = "demolition_king",
                DisplayName = "DemolitionKing",
                Theme = _settings.Themes[0],
                EventArgs = eventArgs,
                CreatedAtUtc = DateTime.UtcNow,
                EarliestCompletionUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5),
                RacePlacement = 1,
                LapTimeSeconds = 35.5,
                WreckCount = 0,
                KnockoutCount = 3,
                RacingMode = "DestructionDerby"
            };

            await service.ProcessCompletionAsync(record);

            // 1st place (25) + 3 knockouts * 50 = 175
            _defaultCommandTriggerService.Verify(x => x.TriggerDefaultCommandEventAsync(
                "race",
                DefaultCommandEventTypes.RacingEnd,
                eventArgs,
                It.Is<Dictionary<string, string>>(dict => dict["Score"] == "175")),
                Times.Once);

            // Knockout trigger fired with knockout-specific bonus points and attacker/victim variables
            _defaultCommandTriggerService.Verify(x => x.TriggerDefaultCommandEventAsync(
                "race",
                DefaultCommandEventTypes.RacingDerbyKnockout,
                eventArgs,
                It.Is<Dictionary<string, string>>(dict =>
                    dict["KnockoutCount"] == "3" &&
                    dict["PointsAwarded"] == "150" &&
                    dict["Attacker"] == "DemolitionKing")),
                Times.Once);

            // RaceWin trigger fired
            _defaultCommandTriggerService.Verify(x => x.TriggerDefaultCommandEventAsync(
                "race",
                DefaultCommandEventTypes.RacingWin,
                eventArgs,
                It.IsAny<Dictionary<string, string>>()),
                Times.Once);
        }

        [Fact]
        public async Task OnCommand_RaceDerby_StartsDerbyLobbyWithDerbyBowlTrack()
        {
            using var service = CreateService();

            _commandHandler.Setup(x => x.GetCommand("race"))
                .Returns(new Command(new BaseCommandProperties { CommandName = "race" }, service));

            var eventArgs = new CommandEventArgs
            {
                Command = "race",
                Arg = "derby",
                Args = ["derby"],
                Name = "streamer",
                DisplayName = "Streamer",
                UserId = "streamer-1",
                IsBroadcaster = true
            };

            await service.OnCommand(this, eventArgs);

            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json =>
                    json.Contains("race_lobby_start") &&
                    json.Contains("DestructionDerby") &&
                    json.Contains("DerbyBowl"))),
                Times.Once);
        }

        [Fact]
        public async Task StartRaceLobbyAsync_WhenSessionActive_QueuesSession()
        {
            using var service = CreateService();

            var firstSession = await service.StartRaceLobbyAsync(60, triggeredBy: "Streamer");
            Assert.NotNull(firstSession);
            Assert.True(firstSession.IsActive);
            Assert.False(firstSession.IsQueued);

            var secondSession = await service.StartRaceLobbyAsync(45, triggeredBy: "Viewer");
            Assert.NotNull(secondSession);
            Assert.False(secondSession.IsActive);
            Assert.True(secondSession.IsQueued);
            Assert.Equal(1, secondSession.QueuePosition);
            Assert.Equal(1, service.GetQueuedSessionCount());

            await service.ClearSessionQueueAsync();
            Assert.Equal(0, service.GetQueuedSessionCount());
        }

        [Fact]
        public async Task OnCommand_RaceStop_ClearsQueueAndStopsSession()
        {
            using var service = CreateService();

            _commandHandler.Setup(x => x.GetCommand("race"))
                .Returns(new Command(new BaseCommandProperties { CommandName = "race" }, service));

            await service.StartRaceLobbyAsync(60, triggeredBy: "Streamer");
            await service.StartRaceLobbyAsync(45, triggeredBy: "Viewer");
            Assert.Equal(1, service.GetQueuedSessionCount());

            var stopArgs = new CommandEventArgs
            {
                Command = "race",
                Arg = "stop",
                Args = ["stop"],
                Name = "streamer",
                DisplayName = "Streamer",
                UserId = "streamer-1",
                IsBroadcaster = true
            };

            await service.OnCommand(this, stopArgs);

            Assert.Equal(0, service.GetQueuedSessionCount());
            Assert.Null(service.GetCurrentSession());
        }

        [Fact]
        public async Task ProcessNextQueuedSessionAsync_ReplaysOverrides_WhenLaunchingQueuedSession()
        {
            using var service = CreateService();
            service.QueuedSessionStartupDelay = TimeSpan.FromMilliseconds(50);

            await service.StartRaceLobbyAsync(60, triggeredBy: "Streamer");

            var tcs = new TaskCompletionSource<DropGameSessionDto>();
            // Enqueue derby session with custom track and laps
            await service.StartRaceLobbyInternalAsync(
                30,
                triggeredBy: "Mod",
                gameModeOverride: RacingGameMode.DestructionDerby,
                trackTypeOverride: RacingTrackType.DerbyBowl,
                lapsOverride: 4,
                completionSource: tcs);

            Assert.Equal(1, service.GetQueuedSessionCount());

            // Stop current session, which kicks off ProcessNextQueuedSessionAsync
            await service.StopSessionAsync("Finished");

            // Await the completion signal from the queued launch
            var activeSession = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.NotNull(activeSession);
            Assert.True(activeSession.IsActive);

            _webSocketMessenger.Verify(x => x.AddToQueue(
                WsTopics.Racing,
                It.Is<string>(json =>
                    json.Contains("race_lobby_start") &&
                    json.Contains("DestructionDerby") &&
                    json.Contains("DerbyBowl") &&
                    json.Contains("\"totalLaps\":4"))),
                Times.Once);
        }

        [Fact]
        public async Task ClearSessionQueueAsync_DuringStartupDelay_CancelsPendingLaunch()
        {
            using var service = CreateService();
            // Long enough that a slow runner can't miss the window, short enough that a launch the clear
            // failed to cancel would start inside the check below.
            service.QueuedSessionStartupDelay = TimeSpan.FromMilliseconds(1500);

            await service.StartRaceLobbyAsync(60, triggeredBy: "Streamer");
            var tcs = new TaskCompletionSource<DropGameSessionDto>();
            await service.StartRaceLobbyInternalAsync(30, triggeredBy: "Mod", completionSource: tcs);
            Assert.Equal(1, service.GetQueuedSessionCount());

            // Stop session to trigger ProcessNextQueuedSessionAsync
            await service.StopSessionAsync("Finished");

            // Synchronize until the request has been dequeued and is reserving the startup window
            for (var i = 0; i < 500 && !service.HasPendingQueuedLaunch; i++)
            {
                await Task.Delay(10);
            }
            Assert.True(service.HasPendingQueuedLaunch);

            // Cancel the queue during the startup delay
            await service.ClearSessionQueueAsync();

            // The queued launch must be canceled
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tcs.Task.WaitAsync(TimeSpan.FromSeconds(2)));

            // Poll past the startup delay so a launch that survived the clear would be seen
            Assert.False(service.HasPendingQueuedLaunch);
            for (var i = 0; i < 20; i++)
            {
                Assert.Null(service.GetCurrentSession());
                await Task.Delay(100);
            }
        }

        [Fact]
        public async Task StartRaceLobbyAsync_DuringQueuedLaunchReservation_EnqueuesIncomingSession()
        {
            using var service = CreateService();
            service.QueuedSessionStartupDelay = TimeSpan.FromMilliseconds(300);

            await service.StartRaceLobbyAsync(60, triggeredBy: "Streamer");
            var queuedTcs = new TaskCompletionSource<DropGameSessionDto>();
            await service.StartRaceLobbyInternalAsync(30, triggeredBy: "Mod", completionSource: queuedTcs);

            // Stop active session to begin reservation for queued session
            await service.StopSessionAsync("Finished");

            for (var i = 0; i < 50 && !service.HasPendingQueuedLaunch; i++)
            {
                await Task.Delay(10);
            }
            Assert.True(service.HasPendingQueuedLaunch);

            // New incoming request arrives while queued session is reserved during startup delay
            var incoming = await service.StartRaceLobbyAsync(45, triggeredBy: "Viewer");
            Assert.True(incoming.IsQueued);
            Assert.Equal(1, incoming.QueuePosition);

            // The reserved queued session starts first
            var startedQueued = await queuedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(startedQueued.IsActive);
            Assert.Equal(30, startedQueued.TotalDurationSeconds);
        }

        [Theory]
        [InlineData("RacingDerby", RacingGameMode.DestructionDerby, RacingTrackType.DerbyBowl)]
        [InlineData("RacingElimination", RacingGameMode.Elimination, null)]
        [InlineData("RacingGrandPrix", RacingGameMode.GrandPrix, null)]
        public async Task StartDropGameSessionHandler_RacingModePresets_ForwardsOverridesToRacingService(
            string gameTypeValue,
            RacingGameMode expectedMode,
            RacingTrackType? expectedTrack)
        {
            var parachute = new Mock<IParachuteDropService>();
            var plinko = new Mock<IPlinkoDropService>();
            var racing = new Mock<IRacingGameService>();

            var handler = new StartDropGameSessionHandler(
                parachute.Object,
                plinko.Object,
                racingGameService: racing.Object);

            var subAction = new StartDropGameSessionType
            {
                GameType = gameTypeValue,
                DurationSeconds = "75",
                ThemeOverrideId = "halloween"
            };

            var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["User"] = "DerbyHost"
            };

            await handler.ExecuteAsync(subAction, variables);

            racing.Verify(x => x.StartRaceLobbyAsync(
                75,
                "halloween",
                "DerbyHost",
                expectedMode,
                expectedTrack,
                null), Times.Once);
        }

        [Fact]
        public async Task RacingGame_EnforcesConfigurableControlCommandMinimumRank_FromChat()
        {
            using var service = CreateService();
            _commandHandler.Setup(x => x.GetCommand("race"))
                .Returns(new Command(new BaseCommandProperties { CommandName = "race" }, service));

            _settings.Racing.AutoStartOnCommand = false;
            _settings.Racing.ControlCommandMinimumRank = Rank.Moderator;

            // VIP tries to start when rank requirement is Moderator -> should not start lobby
            var vipArgs = new CommandEventArgs
            {
                Command = "race",
                Arg = "start",
                Args = ["start"],
                Name = "vipuser",
                DisplayName = "VipUser",
                UserId = "vip-1",
                IsVip = true,
                IsMod = false,
                IsBroadcaster = false
            };
            await service.OnCommand(this, vipArgs);
            Assert.Null(service.GetCurrentSession());

            // Moderator tries to start -> should start lobby
            var modArgs = new CommandEventArgs
            {
                Command = "race",
                Arg = "start",
                Args = ["start"],
                Name = "moduser",
                DisplayName = "ModUser",
                UserId = "mod-1",
                IsMod = true
            };
            await service.OnCommand(this, modArgs);
            Assert.NotNull(service.GetCurrentSession());

            // Change requirement to VIP
            _settings.Racing.ControlCommandMinimumRank = Rank.Vip;

            // Viewer tries to stop -> should be ignored (session still active)
            var viewerArgs = new CommandEventArgs
            {
                Command = "race",
                Arg = "stop",
                Args = ["stop"],
                Name = "vieweruser",
                DisplayName = "ViewerUser",
                UserId = "viewer-1",
                IsMod = false,
                IsVip = false,
                IsBroadcaster = false
            };
            await service.OnCommand(this, viewerArgs);
            Assert.NotNull(service.GetCurrentSession());

            // VIP tries to stop -> allowed because minimum rank is now VIP
            var vipStopArgs = new CommandEventArgs
            {
                Command = "race",
                Arg = "stop",
                Args = ["stop"],
                Name = "vipuser",
                DisplayName = "VipUser",
                UserId = "vip-1",
                IsVip = true
            };
            await service.OnCommand(this, vipStopArgs);
            Assert.Null(service.GetCurrentSession());
        }
    }
}

