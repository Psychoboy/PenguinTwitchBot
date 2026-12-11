using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class GiveawayControllerTests
{
    [Fact]
    public async Task GetState_ReturnsFeatureDisabledWhenGiveawayFeatureOff()
    {
        var controller = CreateController(giveawayEnabled: false);

        var result = await controller.GetState();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<GiveawayStateDto>(ok.Value);
        Assert.False(dto.FeatureEnabled);
        Assert.True(dto.IsClosed);
    }

    [Fact]
    public async Task GetState_ReportsBonusWhenOnlyBonusTicketsEnabled()
    {
        var bonusTickets = Substitute.For<IBonusTickets>();
        bonusTickets.DidUserRedeemBonus("user-77").Returns(true);
        var controller = CreateController(
            giveawayEnabled: false,
            bonusTicketsOverride: bonusTickets,
            streamOnline: true,
            authenticatedUserId: "user-77");

        var result = await controller.GetState();

        var dto = Assert.IsType<GiveawayStateDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.False(dto.FeatureEnabled);
        Assert.True(dto.Bonus.Enabled);
        Assert.True(dto.Bonus.AlreadyClaimed);
        Assert.True(dto.Bonus.StreamOnline);
    }

    [Fact]
    public async Task EnterGiveaway_ReturnsConflictWhenGiveawayIsClosed()
    {
        var controller = CreateController(giveawayEnabled: true, isClosed: true);

        var result = await controller.EnterGiveaway(new EnterGiveawayRequest(5));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status409Conflict, obj.StatusCode);
    }

    [Fact]
    public async Task EnterGiveaway_ReturnsBadRequestForInvalidAmount()
    {
        var controller = CreateController(giveawayEnabled: true, isClosed: false);

        var result = await controller.EnterGiveaway(new EnterGiveawayRequest(0));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task ClaimBonus_UsesAuthenticatedUserId()
    {
        var bonusTickets = Substitute.For<IBonusTickets>();
        bonusTickets.DidUserRedeemBonus("user-77").Returns(false);
        bonusTickets.RedeemBonus("user-77").Returns(true);

        var controller = CreateController(
            giveawayEnabled: true,
            bonusTicketsOverride: bonusTickets,
            streamOnline: true,
            authenticatedUserId: "user-77");

        var result = await controller.ClaimBonus();

        Assert.IsType<NoContentResult>(result);
        await bonusTickets.Received(1).DidUserRedeemBonus("user-77");
        await bonusTickets.Received(1).RedeemBonus("user-77");
    }

    [Fact]
    public async Task ClaimBonus_ReturnsConflictWhenRedeemRejected()
    {
        var bonusTickets = Substitute.For<IBonusTickets>();
        bonusTickets.DidUserRedeemBonus("user-77").Returns(false);
        bonusTickets.RedeemBonus("user-77").Returns(false);

        var controller = CreateController(
            giveawayEnabled: true,
            bonusTicketsOverride: bonusTickets,
            streamOnline: true,
            authenticatedUserId: "user-77");

        var result = await controller.ClaimBonus();

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, obj.StatusCode);
    }

    private static GiveawayController CreateController(
        bool giveawayEnabled,
        bool isClosed = false,
        IBonusTickets? bonusTicketsOverride = null,
        bool streamOnline = false,
        string? authenticatedUserId = null)
    {
        var giveaway = Substitute.For<IGiveawayFeature>();
        giveaway.IsClosed().Returns(isClosed);
        var points = Substitute.For<IPointsSystem>();
        var eventsBonus = Substitute.For<ITwitchEventsBonus>();
        var bonusTickets = bonusTicketsOverride ?? Substitute.For<IBonusTickets>();
        var viewerFeature = Substitute.For<IViewerFeature>();
        var backbone = Substitute.For<IServiceBackbone>();
        backbone.BroadcasterName.Returns("TestChannel");
        backbone.IsOnline.Returns(streamOnline);
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.GiveawayFeature).Returns(giveawayEnabled);
        features.IsEnabled(FeatureKeys.BonusTickets).Returns(true);

        var httpContext = new DefaultHttpContext();
        if (!string.IsNullOrWhiteSpace(authenticatedUserId))
        {
            httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("UserId", authenticatedUserId), new Claim(ClaimTypes.Name, "ViewerName")],
                "Cookies"));
        }

        return new GiveawayController(giveaway, points, eventsBonus, bonusTickets, viewerFeature, backbone, features)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };
    }
}
