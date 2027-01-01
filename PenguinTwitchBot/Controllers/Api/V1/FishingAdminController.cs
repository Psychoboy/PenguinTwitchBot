using PenguinTwitchBot.Services;
using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using static PenguinTwitchBot.Controllers.Api.V1.FishingAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingAdminController(
    IFishingService fishingService,
    IFishingShopService shopService,
    IFishingAnalyticsService analyticsService,
    IFishingSeasonService seasonService,
    IFishingOverlayDisplaySettingsService overlayDisplaySettingsService,
    IFishingAudioResolver audioResolver,
    IFishingFrenzyService frenzyService,
    IFishingMessageSettingsService messageSettingsService,
    IPointsSystem pointsSystem,
    IOverlaySecurityService overlaySecurityService,
    ICommandHandler commandHandler,
    IActionCommandService actionCommandService,
    ILogger<FishingAdminController> logger,
    IDisplayNameResolver? displayNameResolver = null) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(FishingAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingAdminStateDto>> GetState()
    {
        return Ok(await BuildStateAsync());
    }

    [HttpGet("season-preview")]
    [ProducesResponseType(typeof(FishingSeasonDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingSeasonDetailDto>> PreviewSeason() =>
        Ok(FishingSeasonDetailDto.From(await seasonService.PreviewAsync(3)));

    [HttpPost("end-season")]
    [ProducesResponseType(typeof(FishingSeasonDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FishingSeasonDto>> EndSeason([FromBody] EndFishingSeasonRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 100)
        {
            return Problem(title: "Season name needed", detail: "Name the season, using up to 100 characters.", statusCode: StatusCodes.Status400BadRequest);
        }
        return Ok(FishingSeasonDto.From(await seasonService.EndSeasonAsync(name)));
    }

    [HttpPost("simulate")]
    [ProducesResponseType(typeof(FishingSimulationResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingSimulationResultDto>> Simulate([FromBody] RunFishingSimulationRequest? request)
    {
        var iterations = Math.Clamp(request?.Iterations ?? 100, 1, 10000);
        var itemIds = (request?.ShopItemIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var sim = await analyticsService.SimulateFishing(iterations, itemIds);

        var rarityCounts = (sim.RarityCounts ?? [])
            .OrderBy(kv => (int)kv.Key)
            .Select(kv => new FishingSimulationCountItemDto(kv.Key.ToString(), kv.Value))
            .ToList();
        var starCounts = (sim.StarCounts ?? [])
            .OrderByDescending(kv => kv.Key)
            .Select(kv => new FishingSimulationCountItemDto(kv.Key.ToString(), kv.Value))
            .ToList();
        var topFish = (sim.FishCounts ?? [])
            .OrderByDescending(kv => kv.Value)
            .Take(10)
            .Select(kv => new FishingSimulationCountItemDto(kv.Key, kv.Value))
            .ToList();

        return Ok(new FishingSimulationResultDto(
            sim.TotalIterations,
            sim.SuccessfulCatches,
            sim.FailedAttempts,
            sim.LineSnapCount,
            sim.RodSnapCount,
            sim.SnapFailureRatePercent,
            sim.AppliedLineSnapChance,
            sim.AppliedRodSnapChance,
            sim.TotalGold,
            sim.SnapReplacementCostTotal,
            sim.NetGoldAfterSnapCosts,
            sim.AverageGold,
            sim.NetAverageGoldPerAttempt,
            sim.AverageWeight,
            sim.MinWeight,
            sim.MaxWeight,
            sim.HeaviestFish ?? string.Empty,
            sim.BoostModeUsed,
            sim.BoostModeMultiplier,
            sim.ItemsUsed ?? [],
            rarityCounts,
            starCounts,
            topFish));
    }

    private async Task<FishingAdminStateDto> BuildStateAsync()
    {
        var activeCmdName = "fish";
        try
        {
            var dbFishCmd = await commandHandler.GetDefaultCommandByDefaultCommandName("fish");
            if (!string.IsNullOrWhiteSpace(dbFishCmd?.CustomCommandName))
            {
                activeCmdName = dbFishCmd.CustomCommandName.TrimStart('!');
            }
            else
            {
                var fallback = commandHandler.GetCommand("fish");
                if (!string.IsNullOrWhiteSpace(fallback?.CommandProperties?.CommandName))
                {
                    activeCmdName = fallback.CommandProperties.CommandName.TrimStart('!');
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not resolve active fish command name.");
        }

        var hasConflict = false;
        try
        {
            var conflicting = await actionCommandService.GetByCommandNameAsync(activeCmdName);
            hasConflict = conflicting is { Disabled: false };
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not check conflicting fish action command.");
        }

        var overlayKey = string.Empty;
        try
        {
            overlayKey = await overlaySecurityService.GetOverlayKeyAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load overlay key for Fishing Admin.");
        }

        var settings = await fishingService.GetSettings() ?? new FishingSettings();
        settings.LineSnapChance = Math.Clamp(settings.LineSnapChance, 0.0, 1.0);
        settings.RodSnapChance = Math.Clamp(settings.RodSnapChance, 0.0, 1.0);
        settings.ReelJamChance = Math.Clamp(settings.ReelJamChance, 0.0, 1.0);
        settings.TackleBoxLostChance = Math.Clamp(settings.TackleBoxLostChance, 0.0, 1.0);
        settings.NetBreakChance = Math.Clamp(settings.NetBreakChance, 0.0, 1.0);
        settings.ExtraCatchChance = Math.Clamp(settings.ExtraCatchChance, 0.0, 1.0);
        settings.PredatorChance = Math.Clamp(settings.PredatorChance, 0.0, 1.0);
        settings.RepairCostMultiplier = Math.Max(0.0, settings.RepairCostMultiplier);

        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        overlayDisplay.EnsureSoundConfigsInitialized(settings);

        var fishTypes = await fishingService.GetAllFishTypes();
        var shopItems = await shopService.GetAllShopItems();
        var players = await fishingService.GetAllPlayersWithGold();
        var tournaments = await fishingService.GetAllFishingTournaments(100);
        var messages = await messageSettingsService.GetAsync();
        var activeFrenzy = frenzyService.GetActiveFrenzy();
        var pointTypes = (await pointsSystem.GetPointTypes())
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new FishingOptionDto(p.Id.ToString(), p.Name))
            .ToList();

        var playerIds = players.Select(p => p.UserId).ToList();
        var playerNames = displayNameResolver == null ? new Dictionary<string, string>() : await displayNameResolver.ByUserIdsAsync(playerIds);
        var playerLogins = displayNameResolver == null ? new Dictionary<string, string>() : await displayNameResolver.LoginsByUserIdsAsync(playerIds);
        return new FishingAdminStateDto(
            activeCmdName,
            hasConflict,
            overlayKey,
            fishTypes.Select(f => MapFishDto(f, overlayDisplay, audioResolver)).ToList(),
            shopItems.Select(MapShopItemDto).ToList(),
            players.Select(p => new FishingPlayerGoldDto(p.UserId, playerLogins.Get(p.UserId, p.Username), p.TotalGold, playerNames.Get(p.UserId, p.Username))).ToList(),
            settings,
            FishingCatchRewardCalculator.ParseRules(settings.CatchRewardsJson),
            FishingCatchRewardCalculator.ParseQuickTournamentRewards(settings.QuickTournamentRewardsJson),
            overlayDisplay,
            messages,
            new FishingMessageSettings(),
            activeFrenzy == null ? null : MapFrenzyDto(activeFrenzy),
            tournaments.Select(t => MapTournamentDto(t, fishTypes)).ToList(),
            pointTypes);
    }
}
