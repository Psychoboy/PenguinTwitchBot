using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Database.Bot.Models.Points;

namespace PenguinTwitchBot.Test.Controllers;

public class StarshipAdminControllerTests
{
    private static (
        StarshipAdminController Controller,
        StarshipEventsAdminController Events,
        IStarshipExpeditionSettingsStore SettingsStore,
        IStarshipExpeditionService ExpeditionService) CreateController()
    {
        var settingsStore = Substitute.For<IStarshipExpeditionSettingsStore>();
        var expeditionService = Substitute.For<IStarshipExpeditionService>();
        var actionManagement = Substitute.For<IActionManagementService>();
        var pointsSystem = Substitute.For<IPointsSystem>();
        var security = Substitute.For<IOverlaySecurityService>();
        var features = Substitute.For<IFeatureRuntimeCoordinator>();

        var defaults = StarshipExpeditionSettings.NormalizeAndValidate(new StarshipExpeditionSettings());
        settingsStore.LoadAsync(Arg.Any<CancellationToken>()).Returns(defaults);
        settingsStore.ResetToDefaultsAsync(Arg.Any<CancellationToken>()).Returns(defaults);
        expeditionService.GetSnapshotAsync(Arg.Any<CancellationToken>()).Returns((StarshipExpeditionSnapshot?)null);
        expeditionService.GetExpeditionHistoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        actionManagement.GetActionSummariesAsync().Returns(new List<ActionType>());
        pointsSystem.GetPointTypes().Returns(new List<PointType>());
        security.GetOverlayKeyAsync().Returns("starship-key");
        features.IsEnabled(FeatureKeys.DropGames).Returns(true);

        var stateBuilder = new StarshipAdminStateBuilder(
            expeditionService,
            actionManagement,
            pointsSystem,
            security,
            features,
            NullLogger<StarshipAdminStateBuilder>.Instance);

        return (
            new StarshipAdminController(settingsStore, expeditionService, stateBuilder),
            new StarshipEventsAdminController(settingsStore, stateBuilder, OneMegabyteUploadLimit()),
            settingsStore,
            expeditionService);
    }

    private static PenguinTwitchBot.Services.IUploadLimitSettingsService OneMegabyteUploadLimit()
    {
        var limits = Substitute.For<PenguinTwitchBot.Services.IUploadLimitSettingsService>();
        limits.GetMaxUploadSizeMbAsync().Returns(1);
        return limits;
    }

    [Fact]
    public async Task ImportEvents_RefusesJsonOverTheMaxUploadSize()
    {
        var (_, events, settingsStore, _) = CreateController();

        var result = await events.ImportEvents(new StarshipImportEventsRequest(new string('x', 1024 * 1024 + 1), ReplaceAll: true), CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status413PayloadTooLarge, problem.StatusCode);
        await settingsStore.DidNotReceiveWithAnyArgs().SaveAsync(default!, default);
    }

    [Fact]
    public async Task GetState_ReturnsNormalizedSettingsAndMetadata()
    {
        var (controller, _, _, _) = CreateController();

        var result = await controller.GetState(CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var state = Assert.IsType<StarshipAdminStateDto>(ok.Value);

        Assert.True(state.DropGamesEnabled);
        Assert.Equal("starship-key", state.OverlayKey);
        Assert.NotEmpty(state.Metadata.BuiltInRoutes);
        Assert.NotEmpty(state.Metadata.BuiltInSectors);
        Assert.NotEmpty(state.Settings.EventCatalog);
    }

    [Fact]
    public async Task SaveSection_RejectsUnknownSection()
    {
        var (controller, _, _, _) = CreateController();

        var result = await controller.SaveSection("unknown-section", new StarshipExpeditionSettings(), CancellationToken.None);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task SaveSection_ExpeditionPersistsControlRankAndLegs()
    {
        var (controller, _, settingsStore, _) = CreateController();
        StarshipExpeditionSettings? saved = null;
        settingsStore.SaveAsync(Arg.Do<StarshipExpeditionSettings>(s => saved = s), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var incoming = new StarshipExpeditionSettings
        {
            LegCount = 9,
            ControlCommandMinimumRank = Rank.Vip,
            GameEnabled = true
        };

        var result = await controller.SaveSection("expedition", incoming, CancellationToken.None);
        Assert.IsType<OkObjectResult>(result.Result);
        Assert.NotNull(saved);
        Assert.Equal(9, saved!.LegCount);
        Assert.Equal(Rank.Vip, saved.ControlCommandMinimumRank);
        Assert.True(saved.GameEnabled);
    }

    [Fact]
    public async Task DeleteEvent_RejectsBuiltInEvent()
    {
        var (controller, events, _, _) = CreateController();

        var result = await events.DeleteEvent("RouteChoice", CancellationToken.None);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task LiveControl_RejectsUnknownAction()
    {
        var (controller, _, _, _) = CreateController();

        var result = await controller.LiveControl("warp-drive", CancellationToken.None);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task LiveControl_StartPassesSignedInUserId()
    {
        var (controller, _, _, expeditionService) = CreateController();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                [
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "streamer"),
                    new System.Security.Claims.Claim("DisplayName", "Streamer"),
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "123"),
                ], "test"))
            }
        };

        await controller.LiveControl("start", CancellationToken.None);

        await expeditionService.Received(1).StartExpeditionAsync("Streamer", null, null, null, null, Arg.Any<CancellationToken>(), "123");
    }

    [Fact]
    public async Task SaveSection_RejectsNullCustomSectorElementWithBadRequest()
    {
        var (controller, _, _, _) = CreateController();
        var incoming = new StarshipExpeditionSettings
        {
            CustomSectors = [null!]
        };

        var result = await controller.SaveSection("sectors", incoming, CancellationToken.None);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task ValidateAndPreviewEvent_HandlesNullCollectionsWithoutThrowing()
    {
        var (controller, events, _, _) = CreateController();
        var draft = new StarshipEventDefinition(
            "custom-null-test",
            "Null Test",
            "Test",
            null!,
            "",
            "",
            "")
        {
            AllowedSectors = null!,
            SubjectNames = null!,
            Steps = null!
        };

        var result = await events.ValidateAndPreviewEvent(new StarshipEventPreviewRequest(draft), CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsType<StarshipEventPreviewResponse>(ok.Value);
        Assert.False(body.Valid);
        Assert.False(string.IsNullOrWhiteSpace(body.ValidationError));
    }

    [Fact]
    public void DescribeLiveEventRewards_UsesTheProfileBoundToTheActiveEvent()
    {
        var gold = Guid.NewGuid();
        var bound = new StarshipRewardProfile
        {
            Id = "bound",
            Enabled = true,
            SuccessChancePercent = 70,
            Tiers =
            [
                new StarshipRewardTier { Name = "Common", Weight = 3, Rewards = [new StarshipRewardEntry { PointTypeId = gold, PointTypeName = "Gold", Minimum = 5, Maximum = 10 }] },
                new StarshipRewardTier { Name = "Rare", Weight = 1, Rewards = [new StarshipRewardEntry { PointTypeId = gold, PointTypeName = "Gold", Minimum = 50, Maximum = 80, ChancePercent = 50 }] },
            ],
            LossRules = [new StarshipLossRule { PointTypeId = gold, PointTypeName = "Gold", Percent = 25 }],
        };
        var snapshot = new StarshipExpeditionSnapshot
        {
            RewardProfiles = [new StarshipRewardProfile { Id = "other", Enabled = true, EventType = "Asteroids" }, bound],
            EventRewardProfileIds = new(StringComparer.OrdinalIgnoreCase) { ["Asteroids"] = "bound" },
            CurrentEvent = new StarshipExpeditionEventSnapshot { EventType = "Asteroids", Title = "Rocks" },
        };

        var preview = StarshipAdminStateBuilder.DescribeLiveEventRewards(snapshot);

        Assert.Equal("Success 70% / failure 30%. Common 75%: 5-10 Gold (100%); Rare 25%: 50-80 Gold (50%). Unbanked loss: Gold: up to 25%, maximum Unlimited.", preview);
        Assert.Null(StarshipAdminStateBuilder.DescribeLiveEventRewards(new StarshipExpeditionSnapshot()));
    }
}
