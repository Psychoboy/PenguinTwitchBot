using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class GamesHubControllerTests
{
    [Fact]
    public async Task GetHub_ShowsAnOverlayGameAsDisabled_WhenItsOwnSwitchIsOff()
    {
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(Arg.Any<string>()).Returns(true);
        var chatNoise = Substitute.For<IChatNoiseSettingsService>();
        chatNoise.GetSnapshotAsync().Returns(new ChatNoiseSettingsSnapshot(false, false, StreamChatPacingMode.Normal, 0, false));
        var pacing = Substitute.For<IGamePacingService>();
        pacing.GetStatusAsync().Returns(new GamePacingStatus(StreamChatPacingMode.Normal, 0, false, null, null, 0));
        var drop = new DropGamesSettings();
        drop.Racing.GameEnabled = true;
        drop.Platform.GameEnabled = false;
        var dropSettings = Substitute.For<IDropGamesSettingsService>();
        dropSettings.GetSettingsAsync().Returns(drop);
        var starship = Substitute.For<IStarshipExpeditionSettingsStore>();
        starship.LoadAsync(Arg.Any<CancellationToken>()).Returns(new StarshipExpeditionSettings { GameEnabled = false });

        var controller = new GamesHubController(features, chatNoise, pacing, Substitute.For<IActionManagementService>(),
            Substitute.For<ICommandHandler>(), Substitute.For<IPointsSystem>(), dropSettings, starship, Substitute.For<IServiceProvider>());

        var hub = Assert.IsType<GamesHubResponseDto>(Assert.IsType<OkObjectResult>((await controller.GetHub()).Result).Value);
        bool Enabled(string id) => hub.Games.Single(g => g.Id == id).Enabled;

        Assert.False(Enabled("platform"));
        Assert.False(Enabled("starship"));
        Assert.True(Enabled("racing"));
        Assert.True(Enabled("gamble"));
    }
}
