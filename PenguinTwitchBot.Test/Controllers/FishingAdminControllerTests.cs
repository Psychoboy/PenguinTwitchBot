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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveTournament_SetsEndTimeFromStartAndDuration(bool startImmediately)
    {
        var (controller, fishingService, _, _) = CreateController();
        fishingService.SaveFishingTournament(Arg.Any<FishingTournament>())
            .Returns(call => call.Arg<FishingTournament>());
        var scheduledStart = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var rule = new FishingTournamentAdminRewardRuleDto(
            Guid.NewGuid(), (int)FishingTournamentScoreCategory.Largest, null, 1,
            (int)FishingTournamentRewardKind.Points, 100, null, Guid.NewGuid(), null, true);
        var request = new SaveFishingTournamentRequest(
            null, "Tournament", "", (int)FishingTournamentStatus.Scheduled,
            (int)FishingTournamentScoreCategory.Largest, 15, scheduledStart, startImmediately,
            false, null, null, [], [], [rule]);
        var before = DateTime.UtcNow;

        var response = await controller.SaveTournament(request);

        var saved = Assert.IsType<FishingTournamentAdminDto>(Assert.IsType<OkObjectResult>(response.Result).Value);
        Assert.NotNull(saved.StartsAtUtc);
        Assert.Equal(saved.StartsAtUtc.Value.AddMinutes(15), saved.EndsAtUtc);
        if (startImmediately)
        {
            Assert.Equal((int)FishingTournamentStatus.Active, saved.Status);
            Assert.True(saved.Enabled);
            Assert.InRange(saved.StartsAtUtc.Value, before, DateTime.UtcNow);
        }
        else
        {
            Assert.Equal(scheduledStart, saved.StartsAtUtc);
            Assert.False(saved.Enabled);
        }
    }
}
