using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Actions;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Common.Results;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Models.Commands;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.TwitchApi.Auth;
using System.Collections.Concurrent;
using System.Net;
using Xunit;

namespace PenguinTwitchBot.Test;

public class ChatNoiseAndPacingTests
{
    [Fact]
    public async Task GamePacingService_NormalMode_EnforcesGapAfterGameEnded()
    {
        var settings = new Mock<IChatNoiseSettingsService>();
        settings.Setup(s => s.GetSnapshotAsync()).ReturnsAsync(new ChatNoiseSettingsSnapshot(
            SuppressCooldownChatMessages: false,
            SuppressAutomatedPointAddChatMessages: false,
            PacingMode: StreamChatPacingMode.Normal,
            GlobalMinigameGapSeconds: 300,
            QuietModeBlocksAutoGames: true));

        var pacing = new GamePacingService(settings.Object, Mock.Of<ILogger<GamePacingService>>());

        var initial = await pacing.CanStartTimedGameAsync("Parachute", "Viewer1");
        Assert.True(initial.Allowed);

        pacing.NotifyGameEnded("Parachute Drop");

        var blocked = await pacing.CanStartTimedGameAsync("Plinko", "Viewer2");
        Assert.False(blocked.Allowed);
        Assert.Contains("Global game pacing active", blocked.Reason);

        var status = await pacing.GetStatusAsync();
        Assert.True(status.RemainingGapSeconds > 0);

        pacing.ResetCooldown();
        var afterReset = await pacing.CanStartTimedGameAsync("Plinko", "Viewer2");
        Assert.True(afterReset.Allowed);
    }

    [Fact]
    public async Task GamePacingService_QuietMode_BlocksAutoButAllowsManualOverride()
    {
        var settings = new Mock<IChatNoiseSettingsService>();
        settings.Setup(s => s.GetSnapshotAsync()).ReturnsAsync(new ChatNoiseSettingsSnapshot(
            SuppressCooldownChatMessages: true,
            SuppressAutomatedPointAddChatMessages: true,
            PacingMode: StreamChatPacingMode.Quiet,
            GlobalMinigameGapSeconds: 480,
            QuietModeBlocksAutoGames: true));

        var pacing = new GamePacingService(settings.Object, Mock.Of<ILogger<GamePacingService>>());

        var autoAttempt = await pacing.CanStartTimedGameAsync("Golf", "SubAction", isManualDashboardOverride: false);
        Assert.False(autoAttempt.Allowed);

        var manualAttempt = await pacing.CanStartTimedGameAsync("Golf", "Broadcaster", isManualDashboardOverride: true);
        Assert.True(manualAttempt.Allowed);
    }

    [Fact]
    public async Task GamePacingService_BlitzMode_AlwaysAllowsEvenRightAfterGameEnded()
    {
        var settings = new Mock<IChatNoiseSettingsService>();
        settings.Setup(s => s.GetSnapshotAsync()).ReturnsAsync(new ChatNoiseSettingsSnapshot(
            SuppressCooldownChatMessages: false,
            SuppressAutomatedPointAddChatMessages: false,
            PacingMode: StreamChatPacingMode.Blitz,
            GlobalMinigameGapSeconds: 480,
            QuietModeBlocksAutoGames: true));

        var pacing = new GamePacingService(settings.Object, Mock.Of<ILogger<GamePacingService>>());
        pacing.NotifyGameEnded("Parachute Drop");

        var result = await pacing.CanStartTimedGameAsync("Plinko", "SubAction");
        Assert.True(result.Allowed);
    }

    [Fact]
    public void DropGameSessionState_FormatsWinnersSummary_SortedAndTruncated()
    {
        var state = new DropGameSessionState();
        Assert.Equal("No winners this round", state.FormatWinnersSummary());
        Assert.Equal(0, state.WinnerCount);

        state.RecordWin("Alice", 20);
        state.RecordWin("Bob", 50);
        state.RecordWin("Alice", 40); // total 60
        state.RecordWin("Charlie", 30);
        state.RecordWin("Dana", 15);

        Assert.Equal(4, state.WinnerCount);
        var summary = state.FormatWinnersSummary(maxListed: 3);
        Assert.Equal("Alice (60), Bob (50), Charlie (30) +1 more", summary);
    }

    [Fact]
    public async Task FishingCooldownService_SplitsNormalAndTournamentCooldowns()
    {
        var fishingService = new Mock<IFishingService>();
        fishingService.Setup(s => s.GetSettings()).ReturnsAsync(new FishingSettings
        {
            Enabled = true,
            NormalCooldownSeconds = 300,
            TournamentCooldownSeconds = 30
        });

        var tournaments = new List<FishingTournament>();
        fishingService.Setup(s => s.GetCurrentFishingTournaments()).ReturnsAsync(() => tournaments);

        var cooldown = new FishingCooldownService(fishingService.Object);

        // Outside tournament -> acquires 300s cooldown
        var first = await cooldown.TryAcquireCastAsync("user-1");
        Assert.False(first.IsOnCooldown);
        Assert.Equal(300, first.ActiveCooldownSeconds);
        Assert.False(first.IsTournamentActive);

        // Second cast immediately -> blocked with ~300s remaining
        var second = await cooldown.TryAcquireCastAsync("user-1");
        Assert.True(second.IsOnCooldown);
        Assert.True(second.RemainingSeconds > 200);

        // Tournament starts -> remaining cooldown is capped to 30s
        tournaments.Add(new FishingTournament { Status = FishingTournamentStatus.Active, Name = "Blitz Cup" });
        var duringTourney = await cooldown.GetStatusAsync("user-1");
        Assert.True(duringTourney.IsTournamentActive);
        Assert.Equal(30, duringTourney.ActiveCooldownSeconds);
        Assert.True(duringTourney.RemainingSeconds <= 30);
    }

    [Fact]
    public async Task ViewerGameActionService_RespectsFeatureGatesAndSharedFishingCooldown()
    {
        var features = new Mock<IFeatureRuntimeCoordinator>();
        features.Setup(f => f.IsEnabled(FeatureKeys.Fishing)).Returns(true);
        features.Setup(f => f.IsEnabled(FeatureKeys.DropGames)).Returns(false);

        var fishingService = new Mock<IFishingService>();
        fishingService.Setup(s => s.GetSettings()).ReturnsAsync(new FishingSettings
        {
            Enabled = true,
            NormalCooldownSeconds = 120,
            TournamentCooldownSeconds = 30
        });
        fishingService.Setup(s => s.GetCurrentFishingTournaments()).ReturnsAsync([]);

        var gameplay = new Mock<IFishingGameplayService>();
        gameplay.Setup(g => g.PerformFishingAttempt("u1", "angler"))
            .ReturnsAsync(new FishingAttemptResult
            {
                Outcome = FishingAttemptOutcome.CaughtFish,
                FishCatch = new FishCatch
                {
                    Stars = 3,
                    Weight = 4.2,
                    GoldEarned = 95,
                    FishType = new FishType { Name = "Golden Trout" }
                }
            });

        var sharedCooldown = new FishingCooldownService(fishingService.Object);
        var raffleService = new Mock<IRaffleRuntimeService>();
        raffleService.Setup(r => r.GetActiveRaffles(It.IsAny<string?>())).Returns([]);

        var svc = new ViewerGameActionService(
            features.Object,
            fishingService.Object,
            gameplay.Object,
            sharedCooldown,
            Mock.Of<ICommandHandler>(),
            Mock.Of<IParachuteDropService>(),
            Mock.Of<IPlinkoDropService>(),
            raffleService.Object,
            Mock.Of<ILogger<ViewerGameActionService>>());

        Assert.True(svc.HasAnyInteractiveGameFeatureEnabled());

        var cast1 = await svc.CastFishingLineAsync("u1", "angler", "Angler");
        Assert.True(cast1.Success);
        Assert.Equal("Golden Trout", cast1.FishName);

        // Immediately trying again via chat or web hits the same shared cooldown
        var cast2 = await svc.CastFishingLineAsync("u1", "angler", "Angler");
        Assert.False(cast2.Success);
        Assert.True(cast2.OnCooldown);
        Assert.True(cast2.RemainingCooldownSeconds > 0);

        // DropGames disabled -> joining returns clean failure
        var dropJoin = await svc.JoinDropGameAsync("parachute", "u1", "angler", "Angler");
        Assert.False(dropJoin.Success);
    }

    [Fact]
    public async Task ViewerGameActionService_PassesChosenPlatformToPlatformRoulette()
    {
        var features = new Mock<IFeatureRuntimeCoordinator>();
        features.Setup(f => f.IsEnabled(FeatureKeys.DropGames)).Returns(true);
        var platform = new Mock<PenguinTwitchBot.Bot.Commands.Games.Platform.IPlatformRouletteService>();
        platform.Setup(p => p.GetUserSessionEntryStatusAsync("u1", "player")).ReturnsAsync((0, 1, true, (string?)null));
        platform.Setup(p => p.JoinAsync(It.IsAny<CommandEventArgs>(), It.IsAny<string?>(), It.IsAny<bool>())).ReturnsAsync(true);
        platform.Setup(p => p.GetPadChoiceCountAsync()).ReturnsAsync(3);

        var svc = new ViewerGameActionService(
            features.Object,
            Mock.Of<IFishingService>(),
            Mock.Of<IFishingGameplayService>(),
            Mock.Of<IFishingCooldownService>(),
            Mock.Of<ICommandHandler>(),
            Mock.Of<IParachuteDropService>(),
            Mock.Of<IPlinkoDropService>(),
            Mock.Of<IRaffleRuntimeService>(),
            Mock.Of<ILogger<ViewerGameActionService>>(),
            platformRouletteService: platform.Object);

        var result = await svc.JoinDropGameAsync("platform", "u1", "player", "Player", choice: 2);

        Assert.True(result.Success);
        platform.Verify(p => p.JoinAsync(It.Is<CommandEventArgs>(e => e.UserId == "u1"), "2", true), Times.Once);

        var unavailable = await svc.JoinDropGameAsync("platform", "u1", "player", "Player", choice: 8);

        Assert.False(unavailable.Success);
        platform.Verify(p => p.JoinAsync(It.IsAny<CommandEventArgs>(), It.IsAny<string?>(), It.IsAny<bool>()), Times.Once);
    }

    [Fact]
    public async Task RuntimeDefaultCommandHandler_DirectFishingCooldownOverridesDefaultFishCooldown()
    {
        var commandProperties = new DefaultCommand
        {
            CommandName = "fish",
            CustomCommandName = "fish",
            ModuleName = "Fishing",
            Disabled = false,
            UserCooldown = 300,
            GlobalCooldown = 10,
            SayCooldown = false
        };

        var invoked = 0;
        var commandService = new Mock<IBaseCommandService>();
        commandService.Setup(s => s.OnCommand(It.IsAny<object?>(), It.IsAny<CommandEventArgs>()))
            .Callback(() => invoked++)
            .ReturnsAsync(CommandResult.Ok());

        var command = new Command(commandProperties, commandService.Object);

        var commandHandler = new Mock<ICommandHandler>();
        commandHandler.Setup(c => c.GetCommand("fish")).Returns(command);
        commandHandler.Setup(c => c.CheckPermission(commandProperties, It.IsAny<CommandEventArgs>())).ReturnsAsync(true);
        commandHandler.Setup(c => c.IsCoolDownExpired(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(false);

        var fishingCooldown = new Mock<IFishingCooldownService>();
        fishingCooldown.Setup(f => f.GetStatusAsync(string.Empty))
            .ReturnsAsync(new FishingCooldownStatus(false, 0, 30, true, null));

        var handler = new RuntimeDefaultCommandHandler(
            commandHandler.Object,
            Mock.Of<ICommandCostService>(x => x.TryChargeAsync(It.IsAny<BaseCommandProperties>(), It.IsAny<CommandEventArgs>(), It.IsAny<bool>()) == Task.FromResult(true)),
            Mock.Of<ILogger<RuntimeDefaultCommandHandler>>(),
            fishingCooldown.Object);

        var variables = PenguinTwitchBot.Bot.Actions.Utilities.CommandEventArgsConverter.ToDictionary(new CommandEventArgs
        {
            Command = "fish",
            Name = "angler",
            DisplayName = "Angler",
            UserId = "u-1"
        });

        // Direct fishing cooldown (> 0) overrides the Default Command's own cooldown check and stamping
        await handler.ExecuteAsync(new PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.RuntimeDefaultCommandType(), variables, null);
        Assert.Equal(1, invoked);
        commandHandler.Verify(c => c.IsCoolDownExpired(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        commandHandler.Verify(c => c.AddCoolDown(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()), Times.Never);
        commandHandler.Verify(c => c.AddGlobalCooldown(It.IsAny<string>(), It.IsAny<int>()), Times.Never);

        // When direct fishing cooldown is 0, fall back to the Default Command's own cooldown check
        fishingCooldown.Setup(f => f.GetStatusAsync(string.Empty))
            .ReturnsAsync(new FishingCooldownStatus(false, 0, 0, false, null));
        await handler.ExecuteAsync(new PenguinTwitchBot.Database.Bot.Actions.SubActions.Types.RuntimeDefaultCommandType(), variables, null);
        Assert.Equal(1, invoked);
        commandHandler.Verify(c => c.IsCoolDownExpired("angler", "fish"), Times.Once);
    }

    [Fact]
    public async Task GamePacingGate_ReturnsBreakWhenBlocked_AndNullWhenAllowed()
    {
        var settings = new Mock<IChatNoiseSettingsService>();
        settings.Setup(s => s.GetSnapshotAsync()).ReturnsAsync(new ChatNoiseSettingsSnapshot(
            SuppressCooldownChatMessages: false,
            SuppressAutomatedPointAddChatMessages: false,
            PacingMode: StreamChatPacingMode.Quiet,
            GlobalMinigameGapSeconds: 300,
            QuietModeBlocksAutoGames: true));

        using var pacing = new GamePacingService(settings.Object, Mock.Of<ILogger<GamePacingService>>());

        var blocked = await GamePacingGate.TryGateSubActionAsync(pacing, "Parachute", "Viewer1", null, 0);
        Assert.NotNull(blocked);
        Assert.Equal(SubActionOutcome.Break, blocked.Value.Outcome);

        var allowed = await GamePacingGate.TryGateSubActionAsync(null, "Parachute", "Viewer1", null, 0);
        Assert.Null(allowed);
    }

    [Fact]
    public void GamePacingService_ForwardsSettingsChangedToStateChanged()
    {
        var settings = new Mock<IChatNoiseSettingsService>();
        using var pacing = new GamePacingService(settings.Object, Mock.Of<ILogger<GamePacingService>>());

        var fired = 0;
        pacing.StateChanged += () => fired++;

        settings.Raise(s => s.SettingsChanged += null);
        Assert.Equal(1, fired);
    }

    [Fact]
    public async Task ViewerEmoteSessionService_Handles401ReloginAndSignOutCleanup()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10000 });
        var twitchService = new Mock<ITwitchService>();
        twitchService
            .Setup(t => t.GetUserAuthorizedEmotesAsync("bad-token", "u-99"))
            .ThrowsAsync(new HttpRequestException("Unauthorized", null, HttpStatusCode.Unauthorized));

        var svc = new ViewerEmoteSessionService(
            cache,
            twitchService.Object,
            Mock.Of<ILogger<ViewerEmoteSessionService>>());

        var generation = svc.InitializeViewerSession("u-99", "bad-token", refreshToken: null, expiresInSeconds: 3600);
        Assert.True(generation > 0);
        Assert.True(svc.HasViewerSession("u-99"));

        var result = await svc.RefreshViewerEmotesForGenerationAsync("u-99", generation, bypassRateLimit: true);
        Assert.False(result.Success);
        Assert.True(result.NeedsRelogin);
        Assert.False(svc.HasViewerSession("u-99"));

        // Legacy cookie marker and sign-out clearing
        svc.MarkLegacyCookieUser("u-legacy");
        Assert.True(svc.IsLegacyCookieUser("u-legacy"));
        svc.ClearViewerSession("u-legacy");
        Assert.False(svc.IsLegacyCookieUser("u-legacy"));
    }

    [Fact]
    public async Task RaffleRuntimeService_EmptyRaffleEnd_NotifiesPacingOutsideLockWithoutDeadlock()
    {
        var pointTypeId = Guid.NewGuid();
        var pointsSystem = new Mock<IPointsSystem>();
        pointsSystem.Setup(p => p.GetPointTypeById(pointTypeId))
            .ReturnsAsync(new PointType { Id = pointTypeId, Name = "Points" });
        var pacing = new Mock<IGamePacingService>();
        var raffleSvc = new RaffleRuntimeService(
            pointsSystem.Object,
            pacing.Object);

        // Verify calling GetActiveRaffles synchronously inside NotifyGameEnded does not deadlock
        var callbackCount = 0;
        pacing.Setup(p => p.NotifyGameEnded("Empty Waffle")).Callback(() =>
        {
            var active = raffleSvc.GetActiveRaffles(null);
            Assert.Empty(active);
            callbackCount++;
        });

        var startResult = await raffleSvc.StartAsync(new RaffleStartRequest
        {
            RaffleKey = "waffle",
            RaffleName = "Empty Waffle",
            JoinCommand = "!waffle",
            PointGameName = "Waffle",
            PointTypeId = pointTypeId,
            WinnerCount = 1,
            TotalAward = 100
        });
        Assert.True(startResult.Success);

        var endResult = await raffleSvc.EndAsync("waffle");
        Assert.Equal("no_entries", endResult.Status);
        Assert.Equal(1, callbackCount);
    }
}
