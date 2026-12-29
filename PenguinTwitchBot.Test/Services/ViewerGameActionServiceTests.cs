using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Services;
using Xunit;

namespace PenguinTwitchBot.Test.Services;

public class ViewerGameActionServiceTests
{
    [Fact]
    public async Task GetLiveGamesSnapshotAsync_AbortedRequest_DoesNotHideStarshipFromOtherViewers()
    {
        var features = new Mock<IFeatureRuntimeCoordinator>();
        features.Setup(f => f.IsEnabled(FeatureKeys.DropGames)).Returns(true);
        var raffles = new Mock<IRaffleRuntimeService>();
        raffles.Setup(r => r.GetActiveRaffles(It.IsAny<string?>(), It.IsAny<bool>())).Returns([]);

        var fetchStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFetch = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starship = new Mock<IStarshipExpeditionService>();
        starship.Setup(s => s.GetSnapshotAsync(It.IsAny<CancellationToken>()))
            .Returns(async (CancellationToken token) =>
            {
                fetchStarted.TrySetResult();
                await releaseFetch.Task.WaitAsync(token);
                return new StarshipExpeditionSnapshot { Status = StarshipExpeditionStatus.Cruising };
            });

        var service = new ViewerGameActionService(
            features.Object,
            Mock.Of<IFishingService>(),
            Mock.Of<IFishingGameplayService>(),
            Mock.Of<IFishingCooldownService>(),
            Mock.Of<ICommandHandler>(),
            Mock.Of<IParachuteDropService>(),
            Mock.Of<IPlinkoDropService>(),
            raffles.Object,
            NullLogger<ViewerGameActionService>.Instance,
            starshipExpeditionService: starship.Object);

        using var aborted = new CancellationTokenSource();
        var abortedRequest = service.GetLiveGamesSnapshotAsync(null, null, aborted.Token);
        await fetchStarted.Task;
        var otherRequest = service.GetLiveGamesSnapshotAsync(null, null);
        aborted.Cancel();
        releaseFetch.SetResult();

        await abortedRequest;
        Assert.NotNull((await otherRequest).Starship);
    }
}
