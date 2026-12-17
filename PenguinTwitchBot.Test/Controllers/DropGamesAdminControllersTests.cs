using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Balloon;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Curling;
using PenguinTwitchBot.Bot.Commands.Games.Golf;
using PenguinTwitchBot.Bot.Commands.Games.Platform;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Commands.Games.Racing;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Test.Controllers;

public class DropGamesAdminControllersTests
{
    private readonly DropGamesSettings _settings = new();
    private readonly IDropGamesSettingsService _settingsService = Substitute.For<IDropGamesSettingsService>();
    private readonly IOverlaySecurityService _security = Substitute.For<IOverlaySecurityService>();

    public DropGamesAdminControllersTests()
    {
        _settingsService.GetSettingsAsync().Returns(_settings);
        _security.GetOverlayKeyAsync().Returns("overlay-key");
    }

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    private static T OkValue<T>(ActionResult<T> result) => Assert.IsType<T>(Assert.IsType<OkObjectResult>(result.Result).Value);

    [Fact]
    public async Task DropGames_ValidatesPayloadsSavesClearsQueueAndRejectsUnknownTests()
    {
        var plinko = Substitute.For<IPlinkoDropService>();
        var controller = new DropGamesAdminController(
            _settingsService, _security, Substitute.For<IFeatureRuntimeCoordinator>(),
            Substitute.For<IParachuteDropService>(), plinko, Substitute.For<IBalloonAscentService>(),
            NullLogger<DropGamesAdminController>.Instance);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveParachute(null!)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SavePlinko(new PlinkoGameSettings { Buckets = [new PlinkoBucket()] })));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SavePlinko(new PlinkoGameSettings { Buckets = [new PlinkoBucket(), null!] })));
        await _settingsService.DidNotReceive().SaveSettingsAsync(Arg.Any<DropGamesSettings>());

        var payload = new PlinkoGameSettings { GameEnabled = false, Buckets = [new PlinkoBucket(), new PlinkoBucket()] };
        var saved = OkValue(await controller.SavePlinko(payload));
        Assert.Same(payload, saved.Settings);
        Assert.Equal("overlay-key", saved.OverlayKey);
        await _settingsService.Received(1).SaveSettingsAsync(_settings);
        await plinko.Received(1).ClearSessionQueueAsync();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.TestParachute(new DropGameTestActionRequest("explode"))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.TestPlinko(new DropGameTestActionRequest("explode"))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.TestBalloon(new DropGameTestActionRequest("explode"))));
    }

    [Fact]
    public async Task DropGames_ResetRestoresDefaults()
    {
        var controller = new DropGamesAdminController(
            _settingsService, _security, Substitute.For<IFeatureRuntimeCoordinator>(),
            Substitute.For<IParachuteDropService>(), Substitute.For<IPlinkoDropService>(), Substitute.For<IBalloonAscentService>(),
            NullLogger<DropGamesAdminController>.Instance);
        _settings.Balloon.ActiveThemeId = "custom";

        var reset = OkValue(await controller.ResetBalloon());

        Assert.Equal(new BalloonAscentGameSettings().ActiveThemeId, reset.Settings.ActiveThemeId);
        await _settingsService.Received(1).SaveSettingsAsync(_settings);
    }

    [Fact]
    public async Task ExtendedDropGames_ValidatesPayloadsSavesAndRejectsUnknownTests()
    {
        var racing = Substitute.For<IRacingGameService>();
        var platform = Substitute.For<IPlatformRouletteService>();
        var controller = new DropGamesExtendedAdminController(
            _settingsService, _security, Substitute.For<IFeatureRuntimeCoordinator>(),
            Substitute.For<ICurlingGameService>(), Substitute.For<IGolfGameService>(), racing, platform,
            NullLogger<DropGamesExtendedAdminController>.Instance);

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveCurling(null!)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveGolf(null!)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveRacing(null!)));

        var payload = new RacingGameSettings { GameEnabled = false };
        Assert.Same(payload, OkValue(await controller.SaveRacing(payload)).Settings);
        await _settingsService.Received(1).SaveSettingsAsync(_settings);
        await racing.Received(1).ClearSessionQueueAsync();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.TestCurling(new DropGameTestActionRequest("explode"))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.TestGolf(new DropGameTestActionRequest("explode"))));
        var disabled = OkValue(await controller.TestRacing(new DropGameTestActionRequest("explode")));
        Assert.Equal("warning", disabled.Severity);
        _settings.Racing.GameEnabled = true;
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.TestRacing(new DropGameTestActionRequest("explode"))));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SavePlatform(null!)));
        var platformPayload = new PlatformRouletteGameSettings { GameEnabled = false, PadCount = 6 };
        Assert.Same(platformPayload, OkValue(await controller.SavePlatform(platformPayload)).Settings);
        await platform.Received(1).ClearSessionQueueAsync();
        Assert.Equal(5, OkValue(await controller.ResetPlatform()).Settings.PadCount);
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.TestPlatform(new DropGameTestActionRequest("explode"))));
    }
}
