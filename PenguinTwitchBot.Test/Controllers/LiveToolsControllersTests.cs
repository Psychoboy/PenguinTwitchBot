using PenguinTwitchBot.Services;
using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.WheelSpin;
using PenguinTwitchBot.Bot.Core.Database;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models.Giveaway;
using PenguinTwitchBot.Database.Bot.Models.Wheel;

namespace PenguinTwitchBot.Test.Controllers;

public class LiveToolsControllersTests
{
    [Fact]
    public async Task MarkdownController_Preview_RendersHtml()
    {
        var points = Substitute.For<IPointsSystem>();
        var controller = new MarkdownController(points);

        var result = await controller.Preview(new MarkdownPreviewRequest("**Hello**"));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<MarkdownPreviewResponse>(ok.Value);
        Assert.Contains("<strong>Hello</strong>", dto.Html);
    }

    [Fact]
    public async Task StreamTimerController_RejectsDeletingDefaultTimer()
    {
        var timerService = Substitute.For<IStreamTimerService>();
        var controller = new StreamTimerController(timerService);

        var result = await controller.Delete("Default");

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task StreamTimerController_CreateReturnsConflictWhenDuplicate()
    {
        var timerService = Substitute.For<IStreamTimerService>();
        timerService.CreateTimerAsync("Break").Returns(false);
        var controller = new StreamTimerController(timerService);

        var result = await controller.Create(new CreateStreamTimerRequest("Break"));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status409Conflict, obj.StatusCode);
    }

    [Fact]
    public async Task StreamTimerController_CountDownToRejectsPastTime()
    {
        var timerService = Substitute.For<IStreamTimerService>();
        var controller = new StreamTimerController(timerService);

        var result = await controller.CountDownTo("Default", new CountDownToRequest(DateTimeOffset.UtcNow.AddMinutes(-1)));

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(result.Result).StatusCode);
        await timerService.DidNotReceiveWithAnyArgs().CountDownToAsync(default!, default);
    }

    [Fact]
    public async Task GiveawayAdminController_SavePrizeRejectsBlankPrize()
    {
        var controller = new GiveawayAdminController(
            Substitute.For<IGiveawayFeature>(),
            Substitute.For<IDatabaseTools>(),
            Substitute.For<IPointsSystem>(),
            Substitute.For<IViewerFeature>(),
            Substitute.For<IDisplayNameResolver>());

        var result = await controller.SavePrize(new SaveGiveawayPrizeRequest("  ", null, null, null));

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task GiveawayAdminController_AddExclusionCreatesRecord()
    {
        var giveaway = Substitute.For<IGiveawayFeature>();
        var viewers = Substitute.For<IViewerFeature>();
        viewers.GetCurrentUserId("TestBot").Returns("42");
        var controller = CreateGiveawayController(giveaway, viewers);

        var result = await controller.AddExclusion(new CreateGiveawayExclusionRequest(" @TestBot ", null, "Bot account"));

        var created = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var dto = Assert.IsType<GiveawayExclusionDto>(created.Value);
        Assert.Equal("TestBot", dto.Username);
        await giveaway.Received(1).AddExclusion(Arg.Is<GiveawayExclusion>(e => e.UserId == "42" && e.Username == "TestBot"));
    }

    [Fact]
    public async Task GiveawayAdminController_AddExclusionRejectsUnknownViewer()
    {
        var giveaway = Substitute.For<IGiveawayFeature>();
        var controller = CreateGiveawayController(giveaway, Substitute.For<IViewerFeature>());

        var result = await controller.AddExclusion(new CreateGiveawayExclusionRequest("typo", null, null));

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(result.Result).StatusCode);
        await giveaway.DidNotReceiveWithAnyArgs().AddExclusion(default!);
    }

    [Fact]
    public async Task GiveawayAdminController_ReportsUnmatchedExclusions()
    {
        var giveaway = Substitute.For<IGiveawayFeature>();
        giveaway.GetAllExclusions().Returns(
        [
            new GiveawayExclusion { Username = "gone" },
            new GiveawayExclusion { UserId = "7", Username = "oldname" },
        ]);
        var names = Substitute.For<IDisplayNameResolver>();
        names.LoginsByUserIdsAsync(default!).ReturnsForAnyArgs(new Dictionary<string, string> { ["7"] = "newname" });
        var controller = CreateGiveawayController(giveaway, Substitute.For<IViewerFeature>(), names);

        var list = (IReadOnlyList<GiveawayExclusionDto>)((OkObjectResult)(await controller.GetExclusions()).Result!).Value!;

        Assert.Equal([("gone", false), ("newname", true)], list.Select(e => (e.Username, e.IsMatched)));
    }

    private static GiveawayAdminController CreateGiveawayController(
        IGiveawayFeature giveaway,
        IViewerFeature viewers,
        IDisplayNameResolver? names = null)
    {
        if (names == null)
        {
            names = Substitute.For<IDisplayNameResolver>();
            names.LoginsByUserIdsAsync(default!).ReturnsForAnyArgs(new Dictionary<string, string>());
        }
        return new GiveawayAdminController(giveaway, Substitute.For<IDatabaseTools>(), Substitute.For<IPointsSystem>(), viewers, names);
    }

    [Fact]
    public void WheelSpinController_SpinReturnsConflictWhenFeatureDisabled()
    {
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.WheeledGame).Returns(false);
        var controller = new WheelSpinController(
            Substitute.For<IWheelService>(),
            features,
            Substitute.For<IOverlaySecurityService>());

        var result = controller.Spin();

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, obj.StatusCode);
    }

    [Fact]
    public async Task WheelSpinController_CreateSavesValidWheel()
    {
        var wheelService = Substitute.For<IWheelService>();
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        var controller = new WheelSpinController(
            wheelService,
            features,
            Substitute.For<IOverlaySecurityService>());

        var result = await controller.Create(new SaveWheelRequest(
            "Prize Wheel",
            "Congrats {WheelSpinResult}!",
            [new SaveWheelSliceRequest(null, "Slice A", 1), new SaveWheelSliceRequest(null, "Slice B", 2)]));

        var created = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var dto = Assert.IsType<WheelDto>(created.Value);
        Assert.Equal("Prize Wheel", dto.Name);
        Assert.Equal(2, dto.Properties.Count);
        await wheelService.Received(1).AddWheel(Arg.Is<Wheel>(w => w.Name == "Prize Wheel" && w.Properties.Count == 2));
    }
}
