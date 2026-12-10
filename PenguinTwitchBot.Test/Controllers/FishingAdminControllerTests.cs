using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public sealed class FishingAdminControllerTests
{
    private static (
        FishingAdminController Controller,
        IFishingService FishingService,
        IFishingShopService ShopService,
        IFishingFrenzyService FrenzyService) CreateController()
    {
        var fishingService = Substitute.For<IFishingService>();
        var shopService = Substitute.For<IFishingShopService>();
        var inventoryService = Substitute.For<IFishingInventoryService>();
        var analyticsService = Substitute.For<IFishingAnalyticsService>();
        var helpDataService = Substitute.For<IFishingHelpDataService>();
        var overlayDisplayService = Substitute.For<IFishingOverlayDisplaySettingsService>();
        var audioResolver = Substitute.For<IFishingAudioResolver>();
        var frenzyService = Substitute.For<IFishingFrenzyService>();
        var messageSettingsService = Substitute.For<IFishingMessageSettingsService>();
        var pointsSystem = Substitute.For<IPointsSystem>();
        var overlaySecurity = Substitute.For<IOverlaySecurityService>();
        var wsMessenger = Substitute.For<IWebSocketMessenger>();
        var backbone = Substitute.For<IServiceBackbone>();
        var commandHandler = Substitute.For<ICommandHandler>();
        var actionCommandService = Substitute.For<IActionCommandService>();
        var webHostEnv = Substitute.For<IWebHostEnvironment>();
        webHostEnv.WebRootPath.Returns(Path.GetTempPath());
        var imageProcessor = new ImageProcessingService(NullLogger<ImageProcessingService>.Instance);

        var defaultSettings = new FishingSettings();
        fishingService.GetSettings().Returns(defaultSettings);
        fishingService.GetAllFishTypes().Returns([]);
        fishingService.GetAllPlayersWithGold().Returns([]);
        fishingService.GetAllFishingTournaments(Arg.Any<int>()).Returns([]);
        shopService.GetAllShopItems().Returns([]);
        overlayDisplayService.GetAsync().Returns(new FishingOverlayDisplaySettings());
        messageSettingsService.GetAsync().Returns(new FishingMessageSettings());
        pointsSystem.GetPointTypes().Returns(new List<PointType>());
        overlaySecurity.GetOverlayKeyAsync().Returns("fishing-key");
        frenzyService.GetActiveFrenzy().Returns((FishingFrenzyState?)null);
        audioResolver.ResolveForCatch(Arg.Any<FishingSettings?>(), Arg.Any<FishRarity>(), Arg.Any<string?>())
            .Returns(new ResolvedFishingAudioUrls(true, 0.8, "/cast.mp3", "/bite.mp3", "/catch.mp3", "/accident.mp3", "/frenzy.mp3"));

        var controller = new FishingAdminController(
            fishingService,
            shopService,
            inventoryService,
            analyticsService,
            helpDataService,
            overlayDisplayService,
            audioResolver,
            frenzyService,
            messageSettingsService,
            pointsSystem,
            overlaySecurity,
            wsMessenger,
            backbone,
            commandHandler,
            actionCommandService,
            imageProcessor,
            webHostEnv,
            NullLogger<FishingAdminController>.Instance);

        return (controller, fishingService, shopService, frenzyService);
    }

    [Fact]
    public async Task GetState_ReturnsNormalizedAdminState()
    {
        var (controller, _, _, _) = CreateController();

        var result = await controller.GetState();
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var state = Assert.IsType<FishingAdminStateDto>(ok.Value);
        Assert.Equal("fish", state.ActiveFishCommandName);
        Assert.Equal("fishing-key", state.OverlayKey);
        Assert.NotNull(state.OverlayDisplay.CastSound);
    }

    [Fact]
    public async Task SaveCoreSettings_RejectsOutOfOrderRarityThresholds()
    {
        var (controller, _, _, _) = CreateController();
        var req = new SaveFishingCoreSettingsRequest(
            true, false, false, 2.0, 0, 0, false, true, true,
            0.02, 0.0005, 0, 0, 0, 0.25,
            100, 50, 110, 201, 300);

        var result = await controller.SaveCoreSettings(req, CancellationToken.None);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task SaveCoreSettings_PreservesCatchRewardsJson()
    {
        var (controller, fishingService, _, _) = CreateController();
        var existing = new FishingSettings { CatchRewardsJson = "[{\"Enabled\":true}]" };
        fishingService.GetSettings().Returns(existing);

        FishingSettings? saved = null;
        fishingService.UpdateSettings(Arg.Do<FishingSettings>(s => saved = s)).Returns(Task.CompletedTask);

        var req = new SaveFishingCoreSettingsRequest(
            true, true, true, 3.0, 15, 5, true, true, true,
            0.02, 0.0005, 0.01, 0, 0, 0.25,
            35, 60, 110, 201, 300);

        var result = await controller.SaveCoreSettings(req, CancellationToken.None);
        Assert.IsType<OkObjectResult>(result.Result);
        Assert.NotNull(saved);
        Assert.Equal("[{\"Enabled\":true}]", saved!.CatchRewardsJson);
        Assert.Equal(15, saved.NormalCooldownSeconds);
    }

    [Fact]
    public async Task CreateShopItem_RejectsSpecificFishBoostWithoutTargetFish()
    {
        var (controller, _, _, _) = CreateController();
        var req = new SaveShopItemRequest(
            "Broken Lure", "desc", 50,
            (int)FishingBoostType.SpecificFishBoost, 0.25,
            null, null, null, null,
            null, null, (int)EquipmentSlot.Lure,
            null, false, null, null, false, true);

        var result = await controller.CreateShopItem(req);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task StopFrenzy_ReturnsConflictWhenNoActiveFrenzy()
    {
        var (controller, _, _, frenzyService) = CreateController();
        frenzyService.StopFrenzyAsync(Arg.Any<bool>()).Returns(false);

        var result = await controller.StopFrenzy();
        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, obj.StatusCode);
    }

    [Fact]
    public async Task ManagePlayerGold_RejectsInvalidActionAndNonPositiveAdd()
    {
        var (controller, _, _, _) = CreateController();

        var badAction = await controller.ManagePlayerGold(new ManagePlayerGoldRequest("u1", "user1", "double", 10));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(badAction.Result).StatusCode);

        var badAmount = await controller.ManagePlayerGold(new ManagePlayerGoldRequest("u1", "user1", "add", 0));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(badAmount.Result).StatusCode);
    }

    [Fact]
    public async Task StartTournament_ReturnsConflictForSettledTournament()
    {
        var (controller, fishingService, _, _) = CreateController();
        var id = Guid.NewGuid();
        fishingService.StartFishingTournament(id).Returns(new FishingTournament { Id = id, Status = FishingTournamentStatus.Completed });

        var response = await controller.StartTournament(id);

        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(response.Result).StatusCode);
    }

    [Fact]
    public async Task ManagePlayerGold_RejectsOverflowAndInsufficientDebit()
    {
        var (controller, fishingService, _, _) = CreateController();
        fishingService.AddGoldToUser("u1", "user1", 1).Returns(false);
        fishingService.RemoveGoldFromUser("u1", 10).Returns(false);

        var add = await controller.ManagePlayerGold(new ManagePlayerGoldRequest("u1", "user1", "add", 1));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(add.Result).StatusCode);

        var remove = await controller.ManagePlayerGold(new ManagePlayerGoldRequest("u1", "user1", "remove", 10));
        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(remove.Result).StatusCode);
    }

    [Fact]
    public async Task SaveCatchRewards_RejectsReversedRarityBounds()
    {
        var (controller, fishingService, _, _) = CreateController();
        var rule = new FishingCatchRewardRule { PointTypeId = Guid.NewGuid(), MinRarity = FishRarity.Rare, MaxRarity = FishRarity.Common };

        var response = await controller.SaveCatchRewards(new SaveCatchRewardsRequest([rule]), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(response.Result).StatusCode);
        await fishingService.DidNotReceive().UpdateSettings(Arg.Any<FishingSettings>());
    }

    [Fact]
    public async Task QuickTemplateAndLaunch_RejectDuplicatePlacementPointTypeRows()
    {
        var (controller, fishingService, _, _) = CreateController();
        var pointType = Guid.NewGuid();
        List<QuickTournamentRewardEntry> rows =
        [
            new() { Placement = 1, PointTypeId = pointType, Points = 100 },
            new() { Placement = 1, PointTypeId = pointType, Points = 200 },
        ];

        var save = await controller.SaveQuickTournamentTemplate(new SaveQuickTournamentTemplateRequest(rows), CancellationToken.None);
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(save.Result).StatusCode);

        var launch = await controller.LaunchQuickTournament(new LaunchQuickTournamentApiRequest(RewardOverrides: rows));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(launch.Result).StatusCode);
        await fishingService.DidNotReceive().StartQuickTournamentAsync(Arg.Any<QuickTournamentRequest>());

        Assert.Null(FishingAdminController.ValidateQuickRewardEntries(
        [
            new() { Placement = 1, PointTypeId = pointType, Points = 100 },
            new() { Placement = 1, PointTypeId = Guid.NewGuid(), Points = 100 },
        ]));
    }

    [Fact]
    public async Task LaunchQuickTournament_ReportsLaunchedTournamentWhenFrenzyFails()
    {
        var (controller, fishingService, _, frenzyService) = CreateController();
        var tournament = new FishingTournament { Id = Guid.NewGuid(), Name = "Blitz", Status = FishingTournamentStatus.Active, RunDurationMinutes = 10 };
        fishingService.StartQuickTournamentAsync(Arg.Any<QuickTournamentRequest>()).Returns(tournament);
        frenzyService.StartFrenzyAsync(
                Arg.Any<string>(), Arg.Any<int>(), Arg.Any<double>(), Arg.Any<string?>(), Arg.Any<double>(),
                Arg.Any<bool>(), Arg.Any<Guid?>())
            .Returns<FishingFrenzyState>(_ => throw new InvalidOperationException("boom"));

        var response = await controller.LaunchQuickTournament(new LaunchQuickTournamentApiRequest(PairWithFrenzy: true));

        var result = Assert.IsType<QuickTournamentLaunchResultDto>(Assert.IsType<OkObjectResult>(response.Result).Value);
        Assert.Equal(tournament.Id, result.Tournament.Id);
        Assert.False(result.FrenzyActivated);
        Assert.NotNull(result.Warning);
    }

    [Fact]
    public async Task LaunchQuickTournament_PassesExplicitCategoryMode()
    {
        var (controller, fishingService, _, _) = CreateController();
        fishingService.StartQuickTournamentAsync(Arg.Any<QuickTournamentRequest>())
            .Returns(new FishingTournament { Id = Guid.NewGuid(), Name = "All Blitz", Status = FishingTournamentStatus.Active });

        await controller.LaunchQuickTournament(new LaunchQuickTournamentApiRequest(Theme: "All", PairWithFrenzy: false, ThemeIsCategory: true));

        await fishingService.Received(1).StartQuickTournamentAsync(Arg.Is<QuickTournamentRequest>(r => r.Theme == "All" && r.ThemeIsCategory));
    }

    [Fact]
    public async Task UpdateShopItem_PreservesIsConsumable()
    {
        var (controller, _, shopService, _) = CreateController();
        var id = Guid.NewGuid();
        shopService.GetShopItemById(id).Returns(new FishingShopItem { Id = id, Name = "Worms", IsConsumable = true, MaxUses = 5 });

        await controller.UpdateShopItem(id, new SaveShopItemRequest(
            "Worms", "", 3, (int)FishingBoostType.GeneralRarityBoost, 0.05, null, null, null, null, null, null,
            null, 5, false, null, null, false, true));

        await shopService.Received(1).UpdateShopItem(Arg.Is<FishingShopItem>(i => i.IsConsumable));
    }

    [Fact]
    public async Task TestCatchOnOverlay_ReturnsConflictWhenPreviewNotQueued()
    {
        var (controller, _, _, _) = CreateController();
        var response = await controller.TestCatchOnOverlay(new TestCatchRequest("Fish", (int)FishRarity.Common, 1, 1, null, null));

        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(response).StatusCode);
    }

    [Fact]
    public void ComputeEligibleFishIds_NoFiltersMeansAllEnabledFish()
    {
        List<FishType> fish =
        [
            new() { Id = Guid.NewGuid(), Enabled = true, Categories = [] },
            new() { Id = Guid.NewGuid(), Enabled = true, Categories = [] },
            new() { Id = Guid.NewGuid(), Enabled = false, Categories = [] },
        ];

        Assert.Equal(2, FishingAdminController.ComputeEligibleFishIds([], [], fish).Count);
    }
}
