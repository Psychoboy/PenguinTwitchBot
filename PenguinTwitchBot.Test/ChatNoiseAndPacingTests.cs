using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Actions;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Services;
using System.Collections.Concurrent;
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
    public async Task ActionCommandHandler_DirectFishingCooldownOverridesActionCommandCooldown()
    {
        var commandId = Guid.NewGuid();
        var actionCommand = new ActionCommand
        {
            Id = commandId,
            CommandName = "cast",
            Disabled = false,
            UserCooldown = 300,
            GlobalCooldown = 10,
            SayCooldown = false
        };

        var action = new ActionType { Id = Guid.NewGuid(), Name = "Cast Action", Enabled = true };

        var actionCommandService = new Mock<IActionCommandService>();
        actionCommandService.Setup(s => s.GetByCommandNameAsync("cast")).ReturnsAsync(actionCommand);

        var actionManagement = new Mock<IActionManagementService>();
        actionManagement.Setup(s => s.GetActionsByCommandIdEnabledAsync(commandId)).ReturnsAsync([action]);

        var actionService = new Mock<IAction>();
        actionService.Setup(s => s.EnqueueAction(It.IsAny<ConcurrentDictionary<string, string>>(), action)).Returns(Task.CompletedTask);

        var commandHandler = new Mock<ICommandHandler>();
        commandHandler.Setup(c => c.CheckPermission(actionCommand, It.IsAny<CommandEventArgs>())).ReturnsAsync(true);
        commandHandler.Setup(c => c.IsCoolDownExpired(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(false);

        var chatNoise = new Mock<IChatNoiseSettingsService>();
        chatNoise.Setup(c => c.GetFishingChatCommandNameAsync()).ReturnsAsync("cast");
        chatNoise.Setup(c => c.GetSuppressCooldownChatMessagesAsync()).ReturnsAsync(true);

        var fishingCooldown = new Mock<IFishingCooldownService>();
        fishingCooldown.Setup(f => f.GetStatusAsync("u-1"))
            .ReturnsAsync(new FishingCooldownStatus(false, 0, 30, true, null));

        var services = new ServiceCollection();
        services.AddSingleton(actionManagement.Object);
        services.AddSingleton(actionService.Object);
        services.AddSingleton(actionCommandService.Object);
        await using var provider = services.BuildServiceProvider();

        var handler = new ActionCommandHandler(
            provider.GetRequiredService<IServiceScopeFactory>(),
            commandHandler.Object,
            Mock.Of<ILogger<ActionCommandHandler>>(),
            fishingCooldown.Object,
            chatNoise.Object);

        var args = new CommandEventArgs
        {
            Command = "cast",
            Name = "angler",
            DisplayName = "Angler",
            UserId = "u-1"
        };

        // Direct fishing cooldown (> 0) overrides the Action Command's own cooldowns
        await handler.Handle(new RunCommandNotification { EventArgs = args }, CancellationToken.None);
        actionService.Verify(s => s.EnqueueAction(It.IsAny<ConcurrentDictionary<string, string>>(), action), Times.Once);
        commandHandler.Verify(c => c.IsCoolDownExpired(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        commandHandler.Verify(c => c.AddCoolDown(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()), Times.Never);
        commandHandler.Verify(c => c.AddGlobalCooldown(It.IsAny<string>(), It.IsAny<int>()), Times.Never);

        // When direct fishing cooldown reports user is on cooldown, do not enqueue
        fishingCooldown.Setup(f => f.GetStatusAsync("u-1"))
            .ReturnsAsync(new FishingCooldownStatus(true, 18, 30, true, DateTime.UtcNow.AddSeconds(18)));
        await handler.Handle(new RunCommandNotification { EventArgs = args }, CancellationToken.None);
        actionService.Verify(s => s.EnqueueAction(It.IsAny<ConcurrentDictionary<string, string>>(), action), Times.Once);

        // When direct fishing cooldown is 0, fall back to the Action Command's own cooldown check
        fishingCooldown.Setup(f => f.GetStatusAsync("u-1"))
            .ReturnsAsync(new FishingCooldownStatus(false, 0, 0, false, null));
        await handler.Handle(new RunCommandNotification { EventArgs = args }, CancellationToken.None);
        commandHandler.Verify(c => c.IsCoolDownExpired("angler", "cast"), Times.Once);
        actionService.Verify(s => s.EnqueueAction(It.IsAny<ConcurrentDictionary<string, string>>(), action), Times.Once);
    }
}
