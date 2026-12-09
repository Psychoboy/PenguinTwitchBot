using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Models.Commands;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class FishingControllerTests
{
    [Fact]
    public async Task GetStatus_ReturnsFrenzyAndTournamentCountForAnonymousViewer()
    {
        var fishing = Substitute.For<IFishingService>();
        fishing.GetCurrentFishingTournaments().Returns([
            new FishingTournament { Id = Guid.NewGuid(), Name = "T1", Status = FishingTournamentStatus.Active },
            new FishingTournament { Id = Guid.NewGuid(), Name = "T2", Status = FishingTournamentStatus.Scheduled }
        ]);

        var frenzy = Substitute.For<IFishingFrenzyService>();
        frenzy.GetActiveFrenzy().Returns(new FishingFrenzyState
        {
            Name = "Gold Rush",
            RarityMultiplier = 2.0
        });

        var controller = CreateController(fishing: fishing, frenzy: frenzy);

        var result = await controller.GetStatus();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FishingStatusDto>(ok.Value);
        Assert.True(dto.FeatureEnabled);
        Assert.Equal(1, dto.ActiveTournamentCount);
        Assert.NotNull(dto.ActiveFrenzy);
        Assert.Equal("Gold Rush", dto.ActiveFrenzy!.Name);
    }

    [Fact]
    public async Task GetLeaderboard_ReturnsFeatureDisabledWhenFishingOff()
    {
        var controller = CreateController(fishingEnabled: false);

        var result = await controller.GetLeaderboard();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FishingLeaderboardOverviewDto>(ok.Value);
        Assert.False(dto.FeatureEnabled);
        Assert.Empty(dto.ValuableCatches);
    }

    [Fact]
    public async Task GetHelp_ReturnsDefaultFishCommandNameWhenUnset()
    {
        var help = Substitute.For<IFishingHelpDataService>();
        help.GetHelpDataAsync().Returns(new FishingHelpData());

        var handler = Substitute.For<ICommandHandler>();
        handler.GetCommand("fish").Returns((Command?)null);

        var controller = CreateController(help: help, commandHandler: handler);

        var result = await controller.GetHelp();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FishingHelpResponseDto>(ok.Value);
        Assert.Equal("!fish", dto.FishCommandName);
    }

    [Fact]
    public async Task PurchaseItem_CallsPurchaseAndEquipWhenRequested()
    {
        var inventory = Substitute.For<IFishingInventoryService>();
        var itemId = Guid.NewGuid();
        var controller = CreateController(inventory: inventory, authenticatedUserId: "viewer-42");

        var result = await controller.PurchaseItem(itemId, new PurchaseFishingItemRequest(Quantity: 2, EquipImmediately: true));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FishingActionResultDto>(ok.Value);
        Assert.True(dto.Success);
        await inventory.Received(1).PurchaseAndEquipBoost("viewer-42", itemId, 2);
    }

    [Fact]
    public async Task SaveLoadout_ReturnsBadRequestWhenNameBlank()
    {
        var controller = CreateController(authenticatedUserId: "viewer-42");

        var result = await controller.SaveLoadout(new SaveFishingLoadoutRequest("   "));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    private static FishingController CreateController(
        bool fishingEnabled = true,
        IFishingService? fishing = null,
        IFishingLeaderboardService? leaderboard = null,
        IFishingShopService? shop = null,
        IFishingInventoryService? inventory = null,
        IFishingAnalyticsService? analytics = null,
        IFishingHelpDataService? help = null,
        IFishingFrenzyService? frenzy = null,
        IViewerGameActionService? viewerGames = null,
        ICommandHandler? commandHandler = null,
        string? authenticatedUserId = null)
    {
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.Fishing).Returns(fishingEnabled);

        var controller = new FishingController(
            fishing ?? Substitute.For<IFishingService>(),
            leaderboard ?? Substitute.For<IFishingLeaderboardService>(),
            shop ?? Substitute.For<IFishingShopService>(),
            inventory ?? Substitute.For<IFishingInventoryService>(),
            analytics ?? Substitute.For<IFishingAnalyticsService>(),
            help ?? Substitute.For<IFishingHelpDataService>(),
            frenzy ?? Substitute.For<IFishingFrenzyService>(),
            viewerGames ?? Substitute.For<IViewerGameActionService>(),
            features,
            commandHandler ?? Substitute.For<ICommandHandler>());

        var httpContext = new DefaultHttpContext();
        if (!string.IsNullOrWhiteSpace(authenticatedUserId))
        {
            httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("UserId", authenticatedUserId), new Claim(ClaimTypes.Name, "Angler")],
                "Cookies"));
        }

        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        return controller;
    }
}
