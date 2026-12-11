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
        var controller = CreateShopController(inventory: inventory, authenticatedUserId: "viewer-42");

        var result = await controller.PurchaseItem(itemId, new PurchaseFishingItemRequest(Quantity: 2, EquipImmediately: true));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FishingActionResultDto>(ok.Value);
        Assert.True(dto.Success);
        await inventory.Received(1).PurchaseAndEquipBoost("viewer-42", itemId, 2);
    }

    [Fact]
    public async Task SaveLoadout_ReturnsBadRequestWhenNameBlank()
    {
        var controller = CreateInventoryController(authenticatedUserId: "viewer-42");

        var result = await controller.SaveLoadout(new SaveFishingLoadoutRequest("   "));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task GetShop_ExcludesAdminOnlyFromCatalogButKeepsInOwnedItems()
    {
        var publicItem = new FishingShopItem { Id = Guid.NewGuid(), Name = "Public Rod", Enabled = true, IsAdminOnly = false, Cost = 100 };
        var adminItem = new FishingShopItem { Id = Guid.NewGuid(), Name = "Admin Rod", Enabled = true, IsAdminOnly = true, Cost = 9999 };

        var fishing = Substitute.For<IFishingService>();
        fishing.GetAllFishTypes().Returns([]);
        fishing.GetUserGold("viewer-42").Returns(new FishingGold { UserId = "viewer-42", TotalGold = 500 });
        fishing.GetSettings().Returns(new FishingSettings { Enabled = true });

        var shop = Substitute.For<IFishingShopService>();
        shop.GetAllShopItems().Returns([publicItem, adminItem]);
        shop.CalculateDynamicTiers(Arg.Any<List<FishingShopItem>>()).Returns(new Dictionary<Guid, EquipmentTier>());

        var inventory = Substitute.For<IFishingInventoryService>();
        inventory.GetUserBoosts("viewer-42").Returns([
            new UserFishingBoost { Id = Guid.NewGuid(), UserId = "viewer-42", ShopItemId = adminItem.Id, ShopItem = adminItem }
        ]);

        var controller = CreateShopController(fishing: fishing, shop: shop, inventory: inventory, authenticatedUserId: "viewer-42");

        var result = await controller.GetShop();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FishingShopStateDto>(ok.Value);
        Assert.Single(dto.Items);
        Assert.Equal("Public Rod", dto.Items[0].Name);
        Assert.Single(dto.OwnedItems);
        Assert.Equal("Admin Rod", dto.OwnedItems[0].Name);
    }

    private static FishingController CreateController(
        bool fishingEnabled = true,
        IFishingService? fishing = null,
        IFishingLeaderboardService? leaderboard = null,
        IFishingInventoryService? inventory = null,
        IFishingHelpDataService? help = null,
        IFishingFrenzyService? frenzy = null,
        IViewerGameActionService? viewerGames = null,
        ICommandHandler? commandHandler = null,
        string? authenticatedUserId = null) =>
        WithUser(new FishingController(
            fishing ?? Substitute.For<IFishingService>(),
            leaderboard ?? Substitute.For<IFishingLeaderboardService>(),
            inventory ?? Substitute.For<IFishingInventoryService>(),
            help ?? Substitute.For<IFishingHelpDataService>(),
            frenzy ?? Substitute.For<IFishingFrenzyService>(),
            viewerGames ?? Substitute.For<IViewerGameActionService>(),
            Features(fishingEnabled),
            commandHandler ?? Substitute.For<ICommandHandler>()), authenticatedUserId);

    private static FishingShopController CreateShopController(
        IFishingService? fishing = null,
        IFishingShopService? shop = null,
        IFishingInventoryService? inventory = null,
        string? authenticatedUserId = null) =>
        WithUser(new FishingShopController(
            fishing ?? Substitute.For<IFishingService>(),
            shop ?? Substitute.For<IFishingShopService>(),
            inventory ?? Substitute.For<IFishingInventoryService>(),
            Substitute.For<IFishingAnalyticsService>(),
            Features(true)), authenticatedUserId);

    private static FishingInventoryController CreateInventoryController(string? authenticatedUserId = null) =>
        WithUser(new FishingInventoryController(
            Substitute.For<IFishingService>(),
            Substitute.For<IFishingShopService>(),
            Substitute.For<IFishingInventoryService>(),
            Substitute.For<IFishingAnalyticsService>(),
            Features(true)), authenticatedUserId);

    private static IFeatureRuntimeCoordinator Features(bool fishingEnabled)
    {
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.Fishing).Returns(fishingEnabled);
        return features;
    }

    private static T WithUser<T>(T controller, string? authenticatedUserId) where T : ControllerBase
    {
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
