using Microsoft.Extensions.Logging;
using Moq;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Services;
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
}
