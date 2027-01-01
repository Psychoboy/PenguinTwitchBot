using PenguinTwitchBot.Models.Api.V1;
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
    private sealed class Fixture
    {
        public IFishingService FishingService { get; } = Substitute.For<IFishingService>();
        public IFishingShopService ShopService { get; } = Substitute.For<IFishingShopService>();
        public IFishingInventoryService InventoryService { get; } = Substitute.For<IFishingInventoryService>();
        public IFishingAnalyticsService AnalyticsService { get; } = Substitute.For<IFishingAnalyticsService>();
        public IFishingSeasonService SeasonService { get; } = Substitute.For<IFishingSeasonService>();
        public IFishingHelpDataService HelpDataService { get; } = Substitute.For<IFishingHelpDataService>();
        public IFishingOverlayDisplaySettingsService OverlayDisplayService { get; } = Substitute.For<IFishingOverlayDisplaySettingsService>();
        public IFishingAudioResolver AudioResolver { get; } = Substitute.For<IFishingAudioResolver>();
        public IFishingFrenzyService FrenzyService { get; } = Substitute.For<IFishingFrenzyService>();
        public IFishingMessageSettingsService MessageSettingsService { get; } = Substitute.For<IFishingMessageSettingsService>();
        public IPointsSystem PointsSystem { get; } = Substitute.For<IPointsSystem>();
        public IOverlaySecurityService OverlaySecurity { get; } = Substitute.For<IOverlaySecurityService>();
        public IWebSocketMessenger WsMessenger { get; } = Substitute.For<IWebSocketMessenger>();
        public IServiceBackbone Backbone { get; } = Substitute.For<IServiceBackbone>();
        public ICommandHandler CommandHandler { get; } = Substitute.For<ICommandHandler>();
        public IActionCommandService ActionCommandService { get; } = Substitute.For<IActionCommandService>();
        public IWebHostEnvironment WebHostEnv { get; } = Substitute.For<IWebHostEnvironment>();
        public IUploadLimitSettingsService UploadLimits { get; } = Substitute.For<IUploadLimitSettingsService>();

        public Fixture()
        {
            WebHostEnv.WebRootPath.Returns(Path.GetTempPath());
            FishingService.GetSettings().Returns(new FishingSettings());
            FishingService.GetAllFishTypes().Returns([]);
            FishingService.GetAllPlayersWithGold().Returns([]);
            FishingService.GetAllFishingTournaments(Arg.Any<int>()).Returns([]);
            ShopService.GetAllShopItems().Returns([]);
            OverlayDisplayService.GetAsync().Returns(new FishingOverlayDisplaySettings());
            MessageSettingsService.GetAsync().Returns(new FishingMessageSettings());
            PointsSystem.GetPointTypes().Returns(new List<PointType>());
            OverlaySecurity.GetOverlayKeyAsync().Returns("fishing-key");
            FrenzyService.GetActiveFrenzy().Returns((FishingFrenzyState?)null);
            AudioResolver.ResolveForCatch(Arg.Any<FishingSettings?>(), Arg.Any<FishRarity>(), Arg.Any<string?>())
                .Returns(new ResolvedFishingAudioUrls(true, 0.8, "/cast.mp3", "/bite.mp3", "/catch.mp3", "/accident.mp3", "/frenzy.mp3"));
        }

        public FishingAdminController Admin() => new(
            FishingService, ShopService, AnalyticsService, SeasonService, OverlayDisplayService, AudioResolver, FrenzyService,
            MessageSettingsService, PointsSystem, OverlaySecurity, CommandHandler, ActionCommandService,
            NullLogger<FishingAdminController>.Instance);

        public FishingFishAdminController Fish() => new(
            FishingService, HelpDataService, OverlayDisplayService, AudioResolver,
            new FishImageFiles(new ImageProcessingService(NullLogger<ImageProcessingService>.Instance), WebHostEnv, NullLogger<FishImageFiles>.Instance), UploadLimits,
            NullLogger<FishingFishAdminController>.Instance);

        public FishingShopAdminController Shop() => new(ShopService, AnalyticsService, HelpDataService);

        public FishingSettingsAdminController Settings() => new(
            FishingService, HelpDataService, OverlayDisplayService, AudioResolver, FrenzyService,
            MessageSettingsService, WsMessenger, NullLogger<FishingSettingsAdminController>.Instance);

        public FishingTournamentsAdminController Tournaments() => new(
            FishingService, FrenzyService, MessageSettingsService, Backbone,
            NullLogger<FishingTournamentsAdminController>.Instance);

        public FishingPlayersAdminController Players() => new(FishingService, ShopService, InventoryService);
    }

    [Fact]
    public async Task EndSeason_NeedsAName()
    {
        var fixture = new Fixture();

        var result = await fixture.Admin().EndSeason(new EndFishingSeasonRequest("  "));

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(result.Result).StatusCode);
        await fixture.SeasonService.DidNotReceiveWithAnyArgs().EndSeasonAsync(default!);
    }

    [Fact]
    public async Task GetState_ReturnsNormalizedAdminState()
    {
        var f = new Fixture();

        var result = await f.Admin().GetState();
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var state = Assert.IsType<FishingAdminStateDto>(ok.Value);
        Assert.Equal("fish", state.ActiveFishCommandName);
        Assert.Equal("fishing-key", state.OverlayKey);
        Assert.NotNull(state.OverlayDisplay.CastSound);
    }

    [Fact]
    public async Task SaveCoreSettings_RejectsOutOfOrderRarityThresholds()
    {
        var f = new Fixture();
        var req = new SaveFishingCoreSettingsRequest(
            true, false, false, 2.0, 0, 0, false, true, true,
            0.02, 0.0005, 0, 0, 0, 0.25,
            100, 50, 110, 201, 300);

        var result = await f.Settings().SaveCoreSettings(req, CancellationToken.None);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Theory]
    [InlineData(5 * 1024 * 1024 + 1, StatusCodes.Status400BadRequest)]
    [InlineData(3 * 1024 * 1024, StatusCodes.Status404NotFound)]
    public async Task UploadFishImage_UsesConfiguredUploadLimit(long length, int expectedStatus)
    {
        var f = new Fixture();
        f.UploadLimits.GetMaxUploadSizeMbAsync().Returns(5);
        var file = Substitute.For<IFormFile>();
        file.Length.Returns(length);
        file.FileName.Returns("fish.png");

        var result = await f.Fish().UploadFishImage(Guid.NewGuid(), file);

        Assert.Equal(expectedStatus, Assert.IsType<ObjectResult>(result.Result).StatusCode);
    }

    [Fact]
    public async Task UpdateFish_OnAPeopleFish_MarksChangedFieldsAsOverridesAndKeepsEnabled()
    {
        var f = new Fixture();
        var fish = new FishType
        {
            Id = Guid.NewGuid(), Name = "vip", Rarity = FishRarity.Legendary, BaseGold = 600, BaseWeight = 180, Enabled = true,
            PersonUserId = "1", PersonRole = "vip", PersonOverrides = PersonFishOverrides.Image,
            Categories = [new FishCategory { Category = "Mods & VIPs" }],
        };
        f.FishingService.GetFishTypeById(fish.Id).Returns(fish);

        await f.Fish().UpdateFish(fish.Id, new SaveFishTypeRequest("vip", (int)FishRarity.Legendary, 180, 50, false, ["Mods & VIPs"], null));

        Assert.Equal(PersonFishOverrides.Image | PersonFishOverrides.Gold, fish.PersonOverrides);
        Assert.True(fish.Enabled);
        await f.FishingService.Received(1).UpdateFishType(fish);
    }

    [Fact]
    public async Task DeleteFish_RefusesAPeopleFish()
    {
        var f = new Fixture();
        var fish = new FishType { Id = Guid.NewGuid(), PersonUserId = "1" };
        f.FishingService.GetFishTypeById(fish.Id).Returns(fish);

        var result = await f.Fish().DeleteFish(fish.Id);

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(result).StatusCode);
        await f.FishingService.DidNotReceive().DeleteFishType(Arg.Any<Guid>());
    }

    [Fact]
    public async Task SaveCoreSettings_PreservesCatchRewardsJson()
    {
        var f = new Fixture();
        var existing = new FishingSettings { CatchRewardsJson = "[{\"Enabled\":true}]" };
        f.FishingService.GetSettings().Returns(existing);

        FishingSettings? saved = null;
        f.FishingService.UpdateSettings(Arg.Do<FishingSettings>(s => saved = s)).Returns(Task.CompletedTask);

        var req = new SaveFishingCoreSettingsRequest(
            true, true, true, 3.0, 15, 5, true, true, true,
            0.02, 0.0005, 0.01, 0, 0, 0.25,
            35, 60, 110, 201, 300);

        var result = await f.Settings().SaveCoreSettings(req, CancellationToken.None);
        Assert.IsType<OkObjectResult>(result.Result);
        Assert.NotNull(saved);
        Assert.Equal("[{\"Enabled\":true}]", saved!.CatchRewardsJson);
        Assert.Equal(15, saved.NormalCooldownSeconds);
    }

    [Fact]
    public async Task SaveCoreSettings_ClampsBonusEventChances()
    {
        var f = new Fixture();
        f.FishingService.GetSettings().Returns(new FishingSettings());
        FishingSettings? saved = null;
        f.FishingService.UpdateSettings(Arg.Do<FishingSettings>(s => saved = s)).Returns(Task.CompletedTask);

        var req = new SaveFishingCoreSettingsRequest(
            true, false, false, 2.0, 0, 0, false, true, true,
            0.02, 0.0005, 0, 0, 0, 0.25,
            35, 60, 110, 201, 300,
            ExtraCatchChance: 1.5, PredatorChance: -0.2);

        Assert.IsType<OkObjectResult>((await f.Settings().SaveCoreSettings(req, CancellationToken.None)).Result);
        Assert.Equal(1, saved!.ExtraCatchChance);
        Assert.Equal(0, saved.PredatorChance);
    }

    [Fact]
    public async Task SaveCoreSettings_RejectsNonFiniteBonusEventChances()
    {
        var f = new Fixture();
        var req = new SaveFishingCoreSettingsRequest(
            true, false, false, 2.0, 0, 0, false, true, true,
            0.02, 0.0005, 0, 0, 0, 0.25,
            35, 60, 110, 201, 300,
            ExtraCatchChance: double.NaN);

        var obj = Assert.IsType<ObjectResult>((await f.Settings().SaveCoreSettings(req, CancellationToken.None)).Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task CreateShopItem_RejectsSpecificFishBoostWithoutTargetFish()
    {
        var f = new Fixture();
        var req = new SaveShopItemRequest(
            "Broken Lure", "desc", 50,
            (int)FishingBoostType.SpecificFishBoost, 0.25,
            null, null, null, null,
            null, null, (int)EquipmentSlot.Lure,
            null, false, null, null, false, true);

        var result = await f.Shop().CreateShopItem(req);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task StopFrenzy_ReturnsConflictWhenNoActiveFrenzy()
    {
        var f = new Fixture();
        f.FrenzyService.StopFrenzyAsync(Arg.Any<bool>()).Returns(false);

        var result = await f.Settings().StopFrenzy();
        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, obj.StatusCode);
    }

    [Fact]
    public async Task ManagePlayerGold_RejectsInvalidActionAndNonPositiveAdd()
    {
        var f = new Fixture();

        var badAction = await f.Players().ManagePlayerGold(new ManagePlayerGoldRequest("u1", "user1", "double", 10));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(badAction.Result).StatusCode);

        var badAmount = await f.Players().ManagePlayerGold(new ManagePlayerGoldRequest("u1", "user1", "add", 0));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(badAmount.Result).StatusCode);
    }

    [Fact]
    public async Task StartTournament_ReturnsConflictForSettledTournament()
    {
        var f = new Fixture();
        var id = Guid.NewGuid();
        f.FishingService.StartFishingTournament(id).Returns(new FishingTournament { Id = id, Status = FishingTournamentStatus.Completed });

        var response = await f.Tournaments().StartTournament(id);

        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(response.Result).StatusCode);
    }

    [Fact]
    public async Task ManagePlayerGold_RejectsOverflowAndInsufficientDebit()
    {
        var f = new Fixture();
        f.FishingService.AddGoldToUser("u1", "user1", 1).Returns(false);
        f.FishingService.RemoveGoldFromUser("u1", 10).Returns(false);

        var add = await f.Players().ManagePlayerGold(new ManagePlayerGoldRequest("u1", "user1", "add", 1));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(add.Result).StatusCode);

        var remove = await f.Players().ManagePlayerGold(new ManagePlayerGoldRequest("u1", "user1", "remove", 10));
        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(remove.Result).StatusCode);
    }

    [Fact]
    public async Task SaveCatchRewards_RejectsReversedRarityBounds()
    {
        var f = new Fixture();
        var rule = new FishingCatchRewardRule { PointTypeId = Guid.NewGuid(), MinRarity = FishRarity.Rare, MaxRarity = FishRarity.Common };

        var response = await f.Settings().SaveCatchRewards(new SaveCatchRewardsRequest([rule]), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(response.Result).StatusCode);
        await f.FishingService.DidNotReceive().UpdateSettings(Arg.Any<FishingSettings>());
    }

    [Fact]
    public async Task QuickTemplateAndLaunch_RejectDuplicatePlacementPointTypeRows()
    {
        var f = new Fixture();
        var pointType = Guid.NewGuid();
        List<QuickTournamentRewardEntry> rows =
        [
            new() { Placement = 1, PointTypeId = pointType, Points = 100 },
            new() { Placement = 1, PointTypeId = pointType, Points = 200 },
        ];

        var save = await f.Tournaments().SaveQuickTournamentTemplate(new SaveQuickTournamentTemplateRequest(rows), CancellationToken.None);
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(save.Result).StatusCode);

        var launch = await f.Tournaments().LaunchQuickTournament(new LaunchQuickTournamentApiRequest(RewardOverrides: rows));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(launch.Result).StatusCode);
        await f.FishingService.DidNotReceive().StartQuickTournamentAsync(Arg.Any<QuickTournamentRequest>());

        Assert.Null(FishingTournamentsAdminController.ValidateQuickRewardEntries(
        [
            new() { Placement = 1, PointTypeId = pointType, Points = 100 },
            new() { Placement = 1, PointTypeId = Guid.NewGuid(), Points = 100 },
        ]));
    }

    [Fact]
    public async Task LaunchQuickTournament_ReportsLaunchedTournamentWhenFrenzyFails()
    {
        var f = new Fixture();
        var tournament = new FishingTournament { Id = Guid.NewGuid(), Name = "Blitz", Status = FishingTournamentStatus.Active, RunDurationMinutes = 10 };
        f.FishingService.StartQuickTournamentAsync(Arg.Any<QuickTournamentRequest>()).Returns(tournament);
        f.FrenzyService.StartFrenzyAsync(
                Arg.Any<string>(), Arg.Any<int>(), Arg.Any<double>(), Arg.Any<string?>(), Arg.Any<double>(),
                Arg.Any<bool>(), Arg.Any<Guid?>())
            .Returns<FishingFrenzyState>(_ => throw new InvalidOperationException("boom"));

        var response = await f.Tournaments().LaunchQuickTournament(new LaunchQuickTournamentApiRequest(PairWithFrenzy: true));

        var result = Assert.IsType<QuickTournamentLaunchResultDto>(Assert.IsType<OkObjectResult>(response.Result).Value);
        Assert.Equal(tournament.Id, result.Tournament.Id);
        Assert.False(result.FrenzyActivated);
        Assert.NotNull(result.Warning);
    }

    [Fact]
    public async Task LaunchQuickTournament_PassesExplicitCategoryMode()
    {
        var f = new Fixture();
        f.FishingService.StartQuickTournamentAsync(Arg.Any<QuickTournamentRequest>())
            .Returns(new FishingTournament { Id = Guid.NewGuid(), Name = "All Blitz", Status = FishingTournamentStatus.Active });

        await f.Tournaments().LaunchQuickTournament(new LaunchQuickTournamentApiRequest(Theme: "All", PairWithFrenzy: false, ThemeIsCategory: true));

        await f.FishingService.Received(1).StartQuickTournamentAsync(Arg.Is<QuickTournamentRequest>(r => r.Theme == "All" && r.ThemeIsCategory));
    }

    [Fact]
    public async Task UpdateShopItem_PreservesIsConsumable()
    {
        var f = new Fixture();
        var id = Guid.NewGuid();
        f.ShopService.GetShopItemById(id).Returns(new FishingShopItem { Id = id, Name = "Worms", IsConsumable = true, MaxUses = 5 });

        await f.Shop().UpdateShopItem(id, new SaveShopItemRequest(
            "Worms", "", 3, (int)FishingBoostType.GeneralRarityBoost, 0.05, null, null, null, null, null, null,
            null, 5, false, null, null, false, true));

        await f.ShopService.Received(1).UpdateShopItem(Arg.Is<FishingShopItem>(i => i.IsConsumable));
    }

    [Fact]
    public async Task TestCatchOnOverlay_ReturnsConflictWhenPreviewNotQueued()
    {
        var f = new Fixture();
        var response = await f.Settings().TestCatchOnOverlay(new TestCatchRequest("Fish", (int)FishRarity.Common, 1, 1, null, null));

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

        Assert.Equal(2, FishingAdminHelpers.ComputeEligibleFishIds([], [], fish).Count);
    }
}
