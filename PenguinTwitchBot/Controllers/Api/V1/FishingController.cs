using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/fishing")]
[Produces("application/json")]
public sealed class FishingController(
    IFishingService fishingService,
    IFishingLeaderboardService leaderboardService,
    IFishingShopService shopService,
    IFishingInventoryService inventoryService,
    IFishingAnalyticsService analyticsService,
    IFishingHelpDataService helpDataService,
    IFishingFrenzyService frenzyService,
    IViewerGameActionService viewerGameActionService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    ICommandHandler commandHandler) : ControllerBase
{
    [HttpGet("status")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingStatusDto>> GetStatus()
    {
        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        var activeFrenzy = frenzyService.GetActiveFrenzy();
        var frenzyDto = activeFrenzy == null
            ? null
            : new FishingActiveFrenzyDto(activeFrenzy.Name, FishingFrenzyService.BuildBonusSummary(activeFrenzy));

        var tournaments = await fishingService.GetCurrentFishingTournaments();
        var activeTournamentCount = tournaments.Count(t => t.Status == FishingTournamentStatus.Active);

        var userId = User.GetTwitchUserId();
        var username = User.Identity?.Name;
        var isAuthenticated = User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(userId);

        var fishingEnabled = featureEnabled;
        var fishingCanCast = false;
        var castCooldownRemaining = 0;
        var userGold = 0;
        var repairCost = 0;
        var hasBrokenGear = false;

        if (isAuthenticated && !string.IsNullOrWhiteSpace(userId))
        {
            var goldTask = fishingService.GetUserGold(userId);
            var settingsTask = fishingService.GetSettings();
            var equippedTask = inventoryService.GetUserEquippedItems(userId);
            var cooldownTask = viewerGameActionService.GetEffectiveFishingCooldownStatusAsync(userId, username);
            var availabilityTask = viewerGameActionService.GetFishingAvailabilityAsync();
            await Task.WhenAll(goldTask, settingsTask, equippedTask, cooldownTask, availabilityTask);

            fishingEnabled = settingsTask.Result?.Enabled == true;
            fishingCanCast = availabilityTask.Result.CanCast;
            castCooldownRemaining = cooldownTask.Result.RemainingSeconds;
            userGold = goldTask.Result?.TotalGold ?? 0;

            var multiplier = settingsTask.Result?.RepairCostMultiplier ?? 0.0;
            var equipped = equippedTask.Result;
            hasBrokenGear = equipped.Any(e => e.IsBroken);
            repairCost = multiplier > 0
                ? equipped
                    .Where(e => e.ShopItem?.MaxDurability.HasValue == true && (e.CurrentDurability ?? e.ShopItem.MaxDurability.Value) < e.ShopItem.MaxDurability.Value)
                    .Sum(e => inventoryService.CalculateRepairCost(e.ShopItem!, e.CurrentDurability ?? e.ShopItem!.MaxDurability!.Value, multiplier))
                : 0;
        }

        return Ok(new FishingStatusDto(
            FeatureEnabled: featureEnabled,
            FishingEnabled: fishingEnabled,
            FishingCanCast: fishingCanCast,
            CastCooldownRemaining: castCooldownRemaining,
            UserGold: userGold,
            RepairCost: repairCost,
            HasBrokenGear: hasBrokenGear,
            ActiveTournamentCount: activeTournamentCount,
            ActiveFrenzy: frenzyDto));
    }

    [HttpGet("leaderboard")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingLeaderboardOverviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingLeaderboardOverviewDto>> GetLeaderboard(
        [FromQuery] bool personalRecent = false,
        [FromQuery] Guid? fishTypeId = null)
    {
        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        if (!featureEnabled)
        {
            return Ok(new FishingLeaderboardOverviewDto(
                FeatureEnabled: false,
                MyDexSummary: null,
                FishTypesWithCatches: [],
                SelectedFishTypeId: null,
                SelectedFishTopCatches: [],
                ValuableCatches: [],
                GoldLeaderboard: [],
                SnapLossLeaderboard: [],
                RecentCatches: [],
                Dex: null));
        }

        var userId = User.GetTwitchUserId();
        var isAuthenticated = User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(userId);

        var allFishTask = fishingService.GetAllFishTypes();
        var leaderboardFishTask = fishingService.GetFishTypesWithCatches();
        var goldTask = leaderboardService.GetTotalGoldLeaderboard(50);
        var snapTask = leaderboardService.GetSnapLossLeaderboard(50);
        var valuableTask = leaderboardService.GetMostValuableCatchesLeaderboard(50);
        var recentTask = personalRecent && isAuthenticated && !string.IsNullOrWhiteSpace(userId)
            ? leaderboardService.GetUserRecentCatches(userId, 50)
            : leaderboardService.GetRecentCatches(50);

        await Task.WhenAll(allFishTask, leaderboardFishTask, goldTask, snapTask, valuableTask, recentTask);

        var allFish = allFishTask.Result;
        var leaderboardFish = leaderboardFishTask.Result;
        var selectedId = fishTypeId.HasValue && leaderboardFish.Any(f => f.Id == fishTypeId.Value)
            ? fishTypeId.Value
            : leaderboardFish.FirstOrDefault()?.Id;

        var topCatches = selectedId.HasValue
            ? await fishingService.GetTopCatchesForFishType(selectedId.Value, 100)
            : [];

        FishingDexSummaryDto? dexSummaryDto = null;
        FishingDexDto? dexDto = null;

        if (isAuthenticated && !string.IsNullOrWhiteSpace(userId))
        {
            var summaryTask = fishingService.GetUserDexSummaryAsync(userId);
            var bestCatchesTask = fishingService.GetUserBestCatchesForAllFishTypes(userId);
            var catchCountsTask = fishingService.GetUserCatchCountsForAllFishTypes(userId);
            await Task.WhenAll(summaryTask, bestCatchesTask, catchCountsTask);

            var summary = summaryTask.Result;
            if (summary != null)
            {
                dexSummaryDto = new FishingDexSummaryDto(
                    summary.CaughtSpeciesCount,
                    summary.TotalSpeciesCount,
                    summary.CompletionPercent,
                    summary.TotalCatches,
                    summary.TotalGold,
                    summary.BestCatchFishName,
                    summary.BestCatchStars,
                    summary.BestCatchGold);
            }

            var bestByFish = bestCatchesTask.Result;
            var countsByFish = catchCountsTask.Result;
            var entries = allFish.Select(fish =>
            {
                bestByFish.TryGetValue(fish.Id, out var best);
                return new FishingDexEntryDto(
                    Fish: MapFishType(fish),
                    HasCaught: best != null,
                    CatchCount: countsByFish.GetValueOrDefault(fish.Id, 0),
                    UserBest: best == null ? null : MapCatch(best));
            }).ToList();

            var caughtCount = bestByFish.Count;
            var pct = allFish.Count == 0 ? 0 : (int)Math.Round((double)caughtCount / allFish.Count * 100);
            dexDto = new FishingDexDto(caughtCount, allFish.Count, pct, entries);
        }

        return Ok(new FishingLeaderboardOverviewDto(
            FeatureEnabled: true,
            MyDexSummary: dexSummaryDto,
            FishTypesWithCatches: leaderboardFish.Select(MapFishType).ToList(),
            SelectedFishTypeId: selectedId,
            SelectedFishTopCatches: topCatches.Select(MapCatch).ToList(),
            ValuableCatches: valuableTask.Result.Select(MapCatch).ToList(),
            GoldLeaderboard: goldTask.Result.Select(g => new FishingGoldLeaderDto(g.Rank, g.Name, g.Amount)).ToList(),
            SnapLossLeaderboard: snapTask.Result.Select(s => new FishingSnapLossLeaderDto(s.Rank, s.Name, s.TotalGoldLost, s.TotalItemsLost, s.SnapCount)).ToList(),
            RecentCatches: recentTask.Result.Select(MapCatch).ToList(),
            Dex: dexDto));
    }

    [HttpGet("leaderboard/fish/{fishTypeId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingFishTopCatchesDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingFishTopCatchesDto>> GetFishTopCatches(Guid fishTypeId)
    {
        var allFishTask = fishingService.GetFishTypesWithCatches();
        var catchesTask = fishingService.GetTopCatchesForFishType(fishTypeId, 100);
        await Task.WhenAll(allFishTask, catchesTask);

        var fish = allFishTask.Result.FirstOrDefault(f => f.Id == fishTypeId);
        return Ok(new FishingFishTopCatchesDto(
            FishType: fish == null ? null : MapFishType(fish),
            Catches: catchesTask.Result.Select(MapCatch).ToList()));
    }

    [HttpGet("tournaments")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingTournamentsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentsResponseDto>> GetTournaments()
    {
        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        if (!featureEnabled)
        {
            return Ok(new FishingTournamentsResponseDto(false, [], []));
        }

        var currentTask = fishingService.GetCurrentFishingTournaments();
        var pastTask = fishingService.GetPastFishingTournaments();
        var allFishTask = fishingService.GetAllFishTypes();
        await Task.WhenAll(currentTask, pastTask, allFishTask);

        var allFish = allFishTask.Result;
        var current = await MapTournamentsAsync(currentTask.Result, allFish);
        var past = await MapTournamentsAsync(pastTask.Result, allFish);

        return Ok(new FishingTournamentsResponseDto(true, current, past));
    }

    [HttpGet("help")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FishingHelpResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingHelpResponseDto>> GetHelp()
    {
        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        var data = await helpDataService.GetHelpDataAsync();
        var cmd = commandHandler.GetCommand("fish");
        var fishCmdName = cmd?.CommandProperties is PenguinTwitchBot.Database.Bot.Models.Commands.DefaultCommand dc &&
                          !string.IsNullOrWhiteSpace(dc.CustomCommandName)
            ? "!" + dc.CustomCommandName.TrimStart('!')
            : "!fish";

        return Ok(new FishingHelpResponseDto(featureEnabled, fishCmdName, data));
    }

    [HttpGet("shop")]
    [Authorize]
    [ProducesResponseType(typeof(FishingShopStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<FishingShopStateDto>> GetShop()
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return MissingIdentityProblem();
        }

        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        if (!featureEnabled)
        {
            return Ok(new FishingShopStateDto(false, 0, 0, [], [], []));
        }

        var fishTypesTask = fishingService.GetAllFishTypes();
        var shopItemsTask = shopService.GetAllShopItems();
        var userBoostsTask = inventoryService.GetUserBoosts(userId);
        var goldTask = fishingService.GetUserGold(userId);
        var settingsTask = fishingService.GetSettings();
        await Task.WhenAll(fishTypesTask, shopItemsTask, userBoostsTask, goldTask, settingsTask);

        var fishLookup = fishTypesTask.Result.ToDictionary(f => f.Id, f => f.Name);
        var allShopItems = shopItemsTask.Result;
        var tierMap = shopService.CalculateDynamicTiers(allShopItems);
        var shopById = allShopItems.ToDictionary(i => i.Id, i => i);
        var repairMultiplier = settingsTask.Result?.RepairCostMultiplier ?? 0.0;
        var boosts = userBoostsTask.Result;

        var itemsDto = allShopItems
            .Where(i => i.Enabled && !i.IsAdminOnly)
            .Select(i => MapShopItem(i, tierMap, fishLookup))
            .ToList();

        var ownedDto = boosts
            .Select(b =>
            {
                shopById.TryGetValue(b.ShopItemId, out var shopItem);
                shopItem ??= b.ShopItem;
                return MapOwnedItem(b, shopItem, tierMap, fishLookup, repairMultiplier);
            })
            .ToList();

        var equippedIds = boosts.Where(b => b.IsEquipped).Select(b => b.ShopItemId).ToList();

        return Ok(new FishingShopStateDto(
            FeatureEnabled: true,
            UserGold: goldTask.Result?.TotalGold ?? 0,
            RepairCostMultiplier: repairMultiplier,
            Items: itemsDto,
            OwnedItems: ownedDto,
            EquippedItemIds: equippedIds));
    }

    [HttpPost("shop/{shopItemId:guid}/purchase")]
    [Authorize]
    [ProducesResponseType(typeof(FishingActionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<FishingActionResultDto>> PurchaseItem(
        Guid shopItemId,
        [FromBody] PurchaseFishingItemRequest? request)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return MissingIdentityProblem();
        }

        var quantity = Math.Clamp(request?.Quantity ?? 1, 1, 99);
        var equipImmediately = request?.EquipImmediately == true;

        try
        {
            if (equipImmediately)
            {
                await inventoryService.PurchaseAndEquipBoost(userId, shopItemId, quantity);
                return Ok(new FishingActionResultDto(true, "Purchased and equipped item!"));
            }

            await inventoryService.PurchaseBoost(userId, shopItemId, quantity);
            return Ok(new FishingActionResultDto(true, quantity == 1 ? "Item purchased successfully!" : $"{quantity} items purchased successfully!"));
        }
        catch (InvalidOperationException ex)
        {
            return Problem(title: "Purchase failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpGet("shop/{shopItemId:guid}/preview")]
    [Authorize]
    [ProducesResponseType(typeof(FishingItemPreviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FishingItemPreviewDto>> GetItemPreview(Guid shopItemId)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return MissingIdentityProblem();
        }

        var shopItemsTask = shopService.GetAllShopItems();
        var boostsTask = inventoryService.GetUserBoosts(userId);
        var fishTypesTask = fishingService.GetAllFishTypes();
        var settingsTask = fishingService.GetSettings();
        await Task.WhenAll(shopItemsTask, boostsTask, fishTypesTask, settingsTask);

        var allShopItems = shopItemsTask.Result;
        var shopItem = allShopItems.FirstOrDefault(i => i.Id == shopItemId);
        if (shopItem == null)
        {
            return Problem(title: "Item not found", detail: "The requested shop item does not exist.", statusCode: StatusCodes.Status404NotFound);
        }

        var fishLookup = fishTypesTask.Result.ToDictionary(f => f.Id, f => f.Name);
        var tierMap = shopService.CalculateDynamicTiers(allShopItems);
        var shopById = allShopItems.ToDictionary(i => i.Id, i => i);

        var currentEquipped = boostsTask.Result
            .Where(b => b.IsEquipped)
            .Select(b => b.ShopItem ?? (shopById.TryGetValue(b.ShopItemId, out var found) ? found : null))
            .Where(i => i != null)
            .Cast<FishingShopItem>()
            .ToList();

        var projectedEquipped = new List<FishingShopItem>(currentEquipped);
        if (shopItem.EquipmentSlot.HasValue)
        {
            projectedEquipped.RemoveAll(i => i.EquipmentSlot == shopItem.EquipmentSlot);
        }
        if (!projectedEquipped.Any(i => i.Id == shopItem.Id))
        {
            projectedEquipped.Add(shopItem);
        }

        var currentIds = currentEquipped.Select(i => i.Id).Distinct().ToList();
        var projectedIds = projectedEquipped.Select(i => i.Id).Distinct().ToList();
        var boostModeActive = settingsTask.Result?.BoostMode ?? false;
        var boostModeMultiplier = settingsTask.Result?.BoostModeRarityMultiplier ?? 1.0;

        var currentRarityTask = analyticsService.CalculateRarityProbabilities(boostModeActive, boostModeMultiplier, currentIds);
        var newRarityTask = analyticsService.CalculateRarityProbabilities(boostModeActive, boostModeMultiplier, projectedIds);
        var currentFishTask = analyticsService.CalculateCatchProbabilities(boostModeActive, boostModeMultiplier, currentIds);
        var newFishTask = analyticsService.CalculateCatchProbabilities(boostModeActive, boostModeMultiplier, projectedIds);
        await Task.WhenAll(currentRarityTask, newRarityTask, currentFishTask, newFishTask);

        var rows = BuildPreviewComparisonRows(
            shopItem,
            currentEquipped,
            projectedEquipped,
            currentRarityTask.Result,
            newRarityTask.Result,
            currentFishTask.Result,
            newFishTask.Result,
            fishTypesTask.Result);

        return Ok(new FishingItemPreviewDto(MapShopItem(shopItem, tierMap, fishLookup), rows));
    }

    [HttpGet("inventory")]
    [Authorize]
    [ProducesResponseType(typeof(FishingInventoryStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<FishingInventoryStateDto>> GetInventory()
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return MissingIdentityProblem();
        }

        var featureEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing);
        if (!featureEnabled)
        {
            return Ok(new FishingInventoryStateDto(false, 0, 0, [], new(), [], [], []));
        }

        var goldTask = fishingService.GetUserGold(userId);
        var allItemsTask = inventoryService.GetUserBoosts(userId);
        var equippedBySlotTask = inventoryService.GetUserEquipmentBySlot(userId);
        var fishTypesTask = fishingService.GetAllFishTypes();
        var tierMapTask = shopService.GetTierMap();
        var settingsTask = fishingService.GetSettings();
        var loadoutsTask = inventoryService.GetUserLoadouts(userId);
        await Task.WhenAll(goldTask, allItemsTask, equippedBySlotTask, fishTypesTask, tierMapTask, settingsTask, loadoutsTask);

        var fishLookup = fishTypesTask.Result.ToDictionary(f => f.Id, f => f.Name);
        var tierMap = tierMapTask.Result;
        var repairMultiplier = settingsTask.Result?.RepairCostMultiplier ?? 0.0;
        var allItems = allItemsTask.Result;

        var allItemsDto = allItems
            .Select(b => MapOwnedItem(b, b.ShopItem, tierMap, fishLookup, repairMultiplier))
            .ToList();

        var equippedBySlotDto = equippedBySlotTask.Result.ToDictionary(
            kvp => kvp.Key.ToString(),
            kvp => MapOwnedItem(kvp.Value, kvp.Value.ShopItem, tierMap, fishLookup, repairMultiplier));

        var loadoutsDto = loadoutsTask.Result
            .Select(l => new FishingLoadoutDto(l.Id, l.Name))
            .ToList();

        var allSlots = Enum.GetNames<EquipmentSlot>().ToList();
        var equippedIds = allItems.Where(i => i.IsEquipped).Select(i => i.ShopItemId).ToList();

        return Ok(new FishingInventoryStateDto(
            FeatureEnabled: true,
            UserGold: goldTask.Result?.TotalGold ?? 0,
            RepairCostMultiplier: repairMultiplier,
            AllSlots: allSlots,
            EquippedBySlot: equippedBySlotDto,
            AllItems: allItemsDto,
            Loadouts: loadoutsDto,
            EquippedItemIds: equippedIds));
    }

    [HttpGet("inventory/catch-rates")]
    [Authorize]
    [ProducesResponseType(typeof(FishingCatchRatesDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingCatchRatesDto>> GetCatchRates()
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return MissingIdentityProblem();
        }

        var boostsTask = inventoryService.GetUserBoosts(userId);
        var settingsTask = fishingService.GetSettings();
        await Task.WhenAll(boostsTask, settingsTask);

        var equippedIds = boostsTask.Result.Where(i => i.IsEquipped).Select(i => i.ShopItemId).ToList();
        var boostMode = settingsTask.Result?.BoostMode ?? false;
        var boostMult = settingsTask.Result?.BoostModeRarityMultiplier ?? 1.0;

        var rarityTask = analyticsService.CalculateRarityProbabilities(boostMode, boostMult, equippedIds);
        var fishTask = analyticsService.CalculateCatchProbabilities(equippedIds);
        await Task.WhenAll(rarityTask, fishTask);

        var rarityProbs = rarityTask.Result;
        var rarityList = rarityProbs.Probabilities
            .OrderByDescending(kvp => (int)kvp.Key)
            .Select(kvp => new FishingRarityChanceDto(kvp.Key.ToString(), kvp.Value))
            .ToList();

        var topFish = fishTask.Result
            .OrderByDescending(f => f.Value.OverallChance)
            .Take(10)
            .Select(f => new FishingTopFishChanceDto(
                f.Key,
                f.Value.FishName,
                f.Value.Rarity.ToString(),
                f.Value.OverallChance,
                f.Value.ExpectedAttemptsForOneCatch))
            .ToList();

        return Ok(new FishingCatchRatesDto(
            rarityProbs.BoostModeActive,
            rarityProbs.BoostModeMultiplier,
            rarityList,
            rarityProbs.ItemsEquipped.ToList(),
            topFish));
    }

    [HttpPost("inventory/{userBoostId:guid}/equip")]
    [Authorize]
    [ProducesResponseType(typeof(FishingActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingActionResultDto>> EquipItem(Guid userBoostId)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId)) return MissingIdentityProblem();

        try
        {
            await inventoryService.EquipItem(userId, userBoostId);
            return Ok(new FishingActionResultDto(true, "Item equipped successfully."));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Problem(title: "Equip failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("inventory/{userBoostId:guid}/unequip")]
    [Authorize]
    [ProducesResponseType(typeof(FishingActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingActionResultDto>> UnequipItem(Guid userBoostId)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId)) return MissingIdentityProblem();

        try
        {
            await inventoryService.UnequipItem(userId, userBoostId);
            return Ok(new FishingActionResultDto(true, "Item unequipped successfully."));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Problem(title: "Unequip failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("inventory/{userBoostId:guid}/sell")]
    [Authorize]
    [ProducesResponseType(typeof(FishingActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingActionResultDto>> SellItem(Guid userBoostId)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId)) return MissingIdentityProblem();

        try
        {
            await inventoryService.SellItem(userId, userBoostId);
            return Ok(new FishingActionResultDto(true, "Item sold successfully."));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Problem(title: "Sell failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("inventory/{userBoostId:guid}/repair")]
    [Authorize]
    [ProducesResponseType(typeof(FishingActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingActionResultDto>> RepairItem(Guid userBoostId)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId)) return MissingIdentityProblem();

        var settings = await fishingService.GetSettings();
        var multiplier = settings?.RepairCostMultiplier ?? 0.0;
        if (multiplier <= 0)
        {
            return Problem(title: "Repair disabled", detail: "Repair feature is currently disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        try
        {
            var charged = await inventoryService.RepairItem(userId, userBoostId, multiplier, User.Identity?.Name);
            return Ok(new FishingActionResultDto(true, $"Repaired item for {charged:N0} gold!", charged));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Problem(title: "Repair failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("inventory/repair-all")]
    [Authorize]
    [ProducesResponseType(typeof(FishingActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingActionResultDto>> RepairAllEquipped()
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId)) return MissingIdentityProblem();

        var settings = await fishingService.GetSettings();
        var multiplier = settings?.RepairCostMultiplier ?? 0.0;
        if (multiplier <= 0)
        {
            return Problem(title: "Repair disabled", detail: "Repair feature is currently disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        try
        {
            var charged = await inventoryService.RepairAllEquippedItems(userId, multiplier, User.Identity?.Name);
            return Ok(new FishingActionResultDto(true, $"Repaired all equipped gear for {charged:N0} gold!", charged));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Problem(title: "Repair failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("loadouts")]
    [Authorize]
    [ProducesResponseType(typeof(FishingLoadoutDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingLoadoutDto>> SaveLoadout([FromBody] SaveFishingLoadoutRequest request)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId)) return MissingIdentityProblem();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Invalid name", detail: "A loadout preset name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            var saved = await inventoryService.SaveCurrentLoadout(userId, request.Name.Trim());
            return Ok(new FishingLoadoutDto(saved.Id, saved.Name));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Problem(title: "Save loadout failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("loadouts/{loadoutId:guid}/apply")]
    [Authorize]
    [ProducesResponseType(typeof(FishingActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingActionResultDto>> ApplyLoadout(Guid loadoutId)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId)) return MissingIdentityProblem();

        try
        {
            var result = await inventoryService.ApplyLoadout(userId, loadoutId);
            var msg = result.MissingItems.Count > 0
                ? $"Applied '{result.LoadoutName}' ({result.EquippedCount} equipped). Missing/depleted: {string.Join(", ", result.MissingItems)}"
                : $"Applied loadout '{result.LoadoutName}' ({result.EquippedCount} items equipped)!";
            return Ok(new FishingActionResultDto(true, msg));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Problem(title: "Apply loadout failed", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpDelete("loadouts/{loadoutId:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteLoadout(Guid loadoutId)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId)) return MissingIdentityProblem();

        await inventoryService.DeleteLoadout(userId, loadoutId);
        return NoContent();
    }

    private ActionResult MissingIdentityProblem() =>
        Problem(
            title: "Unauthorized",
            detail: "Unable to resolve your Twitch user identity.",
            statusCode: StatusCodes.Status401Unauthorized);

    private static FishingFishTypeDto MapFishType(FishType fish) =>
        new(
            Id: fish.Id,
            Name: fish.Name,
            Rarity: fish.Rarity.ToString(),
            RarityValue: (int)fish.Rarity,
            BaseWeight: fish.BaseWeight,
            ThumbnailUrl: string.IsNullOrWhiteSpace(fish.ImageFileName) ? null : FishImageHelper.GetImagePath(fish.ImageFileName, ImageSize.Thumbnail),
            MediumImageUrl: string.IsNullOrWhiteSpace(fish.ImageFileName) ? null : FishImageHelper.GetImagePath(fish.ImageFileName, ImageSize.Medium),
            Categories: fish.Categories.Select(c => c.Category).ToList());

    private static FishingCatchRowDto MapCatch(FishCatch fishCatch) =>
        new(
            UserId: fishCatch.UserId,
            Username: fishCatch.Username,
            FishTypeId: fishCatch.FishTypeId,
            FishName: fishCatch.FishType?.Name ?? "Unknown",
            FishRarity: (fishCatch.FishType?.Rarity ?? FishRarity.Common).ToString(),
            ThumbnailUrl: string.IsNullOrWhiteSpace(fishCatch.FishType?.ImageFileName)
                ? null
                : FishImageHelper.GetImagePath(fishCatch.FishType!.ImageFileName!, ImageSize.Thumbnail),
            Stars: fishCatch.Stars,
            Weight: fishCatch.Weight,
            GoldEarned: fishCatch.GoldEarned,
            CaughtAtUtc: DateTime.SpecifyKind(fishCatch.CaughtAt, DateTimeKind.Utc));

    private async Task<List<FishingTournamentDto>> MapTournamentsAsync(
        List<FishingTournament> tournaments,
        List<FishType> allFish)
    {
        var results = new List<FishingTournamentDto>(tournaments.Count);
        foreach (var tournament in tournaments)
        {
            var standingsTask = fishingService.GetFishingTournamentStandings(tournament.Id);
            var rewardStandingsTask = fishingService.GetFishingTournamentRewardStandings(tournament.Id);
            await Task.WhenAll(standingsTask, rewardStandingsTask);

            var rewardStandings = rewardStandingsTask.Result;
            var eligibleNames = ResolveEligibleFishNames(tournament, allFish);
            var rules = tournament.RewardRules
                .OrderBy(r => r.Placement)
                .Select(rule =>
                {
                    rewardStandings.TryGetValue(rule.Id, out var holder);
                    return new FishingTournamentRewardRuleDto(
                        Id: rule.Id,
                        Placement: rule.Placement,
                        Label: FormatRewardRule(rule),
                        Enabled: rule.Enabled,
                        HolderUsername: holder?.Username,
                        HolderScore: holder?.Score);
                })
                .ToList();

            results.Add(new FishingTournamentDto(
                Id: tournament.Id,
                Name: tournament.Name,
                Description: tournament.Description,
                Status: tournament.Status.ToString(),
                PrimaryScoreCategory: tournament.PrimaryScoreCategory.ToString(),
                EligibleFishNames: eligibleNames,
                Standings: standingsTask.Result
                    .Select(s => new FishingTournamentStandingDto(s.Rank, s.Username, s.Score, s.CatchCount))
                    .ToList(),
                RewardRules: rules,
                EntryFeeAmount: tournament.EntryFeeAmount,
                EntryFeePointTypeName: tournament.EntryFeePointType?.Name,
                StartsAtUtc: tournament.StartsAtUtc,
                EndsAtUtc: tournament.EndsAtUtc));
        }

        return results;
    }

    private static List<string> ResolveEligibleFishNames(FishingTournament tournament, List<FishType> allFish)
    {
        var categorySet = tournament.EligibleCategories
            .Select(c => c.Category)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var names = tournament.EligibleFish
            .Select(fish => fish.FishType?.Name)
            .OfType<string>()
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (categorySet.Count > 0)
        {
            foreach (var fish in allFish)
            {
                if (fish.Categories.Any(c => categorySet.Contains(c.Category)))
                {
                    names.Add(fish.Name);
                }
            }
        }

        return [.. names.OrderBy(name => name)];
    }

    private static string FormatRewardRule(FishingTournamentRewardRule rewardRule)
    {
        var placementLabel = rewardRule.Placement switch
        {
            1 => "1st place",
            2 => "2nd place",
            3 => "3rd place",
            >= 4 and <= 10 => $"{rewardRule.Placement}th place",
            _ => $"Top {rewardRule.Placement}"
        };

        var rewardLabel = rewardRule.RewardKind == FishingTournamentRewardKind.EntryFeePercentage
            ? $"{rewardRule.EntryFeePercentage ?? 0}% of entry fees"
            : $"{rewardRule.Points:N0} {rewardRule.PointType?.Name ?? "points"}";

        if (rewardRule.GoldAmount is > 0)
        {
            rewardLabel += $" + {rewardRule.GoldAmount:N0} gold";
        }

        var categoryLabel = rewardRule.ScoreCategory == FishingTournamentScoreCategory.SpecificFish && rewardRule.TargetFishType != null
            ? rewardRule.TargetFishType.Name
            : rewardRule.ScoreCategory.ToString();

        return $"{placementLabel} - {categoryLabel} - {rewardLabel}";
    }

    private static FishingShopItemDto MapShopItem(
        FishingShopItem item,
        Dictionary<Guid, EquipmentTier> tierMap,
        Dictionary<Guid, string> fishLookup)
    {
        var tier = tierMap.GetValueOrDefault(item.Id, EquipmentTier.Entry);
        var targetFishName = item.TargetFishTypeId.HasValue && fishLookup.TryGetValue(item.TargetFishTypeId.Value, out var name)
            ? name
            : null;

        return new FishingShopItemDto(
            Id: item.Id,
            Name: item.Name,
            Description: item.Description,
            Cost: item.Cost,
            EquipmentSlot: item.EquipmentSlot?.ToString(),
            Tier: tier.ToString(),
            TierValue: (int)tier,
            IsConsumable: item.IsConsumable,
            MaxUses: item.MaxUses,
            MaxDurability: item.MaxDurability,
            DurabilityLossPerUse: item.DurabilityLossPerUse,
            DisableBreaking: item.DisableBreaking,
            TargetFishTypeId: item.TargetFishTypeId,
            TargetFishName: targetFishName,
            TargetCategory: item.TargetCategory,
            Boosts: MapBoosts(item));
    }

    private FishingOwnedItemDto MapOwnedItem(
        UserFishingBoost boost,
        FishingShopItem? shopItem,
        Dictionary<Guid, EquipmentTier> tierMap,
        Dictionary<Guid, string> fishLookup,
        double repairCostMultiplier)
    {
        var tier = shopItem != null ? tierMap.GetValueOrDefault(shopItem.Id, EquipmentTier.Entry) : EquipmentTier.Entry;
        var targetFishName = shopItem?.TargetFishTypeId.HasValue == true && fishLookup.TryGetValue(shopItem.TargetFishTypeId.Value, out var name)
            ? name
            : null;

        var canSell = shopItem != null && FishingInventorySellRules.CanSell(boost, shopItem);
        var sellPrice = shopItem != null && canSell ? FishingInventorySellRules.GetSellPrice(shopItem, boost) : 0;
        var repairCost = repairCostMultiplier > 0 && shopItem?.MaxDurability.HasValue == true && (boost.CurrentDurability ?? shopItem.MaxDurability.Value) < shopItem.MaxDurability.Value
            ? inventoryService.CalculateRepairCost(shopItem, boost.CurrentDurability ?? shopItem.MaxDurability.Value, repairCostMultiplier)
            : 0;

        return new FishingOwnedItemDto(
            Id: boost.Id,
            ShopItemId: boost.ShopItemId,
            Name: shopItem?.Name ?? "Unknown Item",
            Description: shopItem?.Description,
            EquipmentSlot: shopItem?.EquipmentSlot?.ToString(),
            Tier: tier.ToString(),
            TierValue: (int)tier,
            IsEquipped: boost.IsEquipped,
            IsBroken: boost.IsBroken,
            RemainingUses: boost.RemainingUses,
            MaxUses: shopItem?.MaxUses,
            CurrentDurability: boost.CurrentDurability,
            MaxDurability: shopItem?.MaxDurability,
            DisableBreaking: shopItem?.DisableBreaking == true,
            TargetFishName: targetFishName,
            TargetCategory: shopItem?.TargetCategory,
            PurchasedAtUtc: DateTime.SpecifyKind(boost.PurchasedAt, DateTimeKind.Utc),
            CanSell: canSell,
            SellPrice: sellPrice,
            RepairCost: repairCost,
            Boosts: shopItem != null ? MapBoosts(shopItem) : []);
    }

    private static List<FishingBoostEffectDto> MapBoosts(FishingShopItem item)
    {
        var list = new List<FishingBoostEffectDto>
        {
            new(item.BoostType.ToString(), GetBoostTypeDisplay(item.BoostType), item.BoostAmount, FishingBoostDisplayHelper.FormatPercent(item.BoostAmount))
        };

        if (item.BoostType2.HasValue && item.BoostAmount2.HasValue)
        {
            list.Add(new(item.BoostType2.Value.ToString(), GetBoostTypeDisplay(item.BoostType2.Value), item.BoostAmount2.Value, FishingBoostDisplayHelper.FormatPercent(item.BoostAmount2.Value)));
        }

        if (item.BoostType3.HasValue && item.BoostAmount3.HasValue)
        {
            list.Add(new(item.BoostType3.Value.ToString(), GetBoostTypeDisplay(item.BoostType3.Value), item.BoostAmount3.Value, FishingBoostDisplayHelper.FormatPercent(item.BoostAmount3.Value)));
        }

        return list;
    }

    private static string GetBoostTypeDisplay(FishingBoostType boostType) => boostType switch
    {
        FishingBoostType.GeneralRarityBoost => "Rarity Boost",
        FishingBoostType.SpecificFishBoost => "Fish-Specific",
        FishingBoostType.SpecificCategoryBoost => "Category-Specific",
        FishingBoostType.WeightBoost => "Weight Boost",
        FishingBoostType.StarBoost => "Star Boost",
        _ => boostType.ToString()
    };

    private static List<FishingComparisonRowDto> BuildPreviewComparisonRows(
        FishingShopItem shopItem,
        List<FishingShopItem> currentEquipped,
        List<FishingShopItem> projectedEquipped,
        RarityProbability? currentRarity,
        RarityProbability? newRarity,
        Dictionary<Guid, FishProbability>? currentFish,
        Dictionary<Guid, FishProbability>? newFish,
        List<FishType> allFishTypes)
    {
        var rows = new List<FishingComparisonRowDto>();
        static void AddPercentRow(List<FishingComparisonRowDto> target, string metric, double currentVal, double newVal)
        {
            var diff = newVal - currentVal;
            target.Add(new FishingComparisonRowDto(
                metric,
                $"{currentVal:F1}%",
                $"{newVal:F1}%",
                $"{diff:F1}%",
                diff));
        }

        static bool HasBoost(FishingShopItem? item, FishingBoostType type) =>
            item != null && (item.BoostType == type || item.BoostType2 == type || item.BoostType3 == type);

        static double SumBoost(List<FishingShopItem> items, FishingBoostType type)
        {
            var total = 0.0;
            foreach (var i in items)
            {
                if (i.BoostType == type) total += i.BoostAmount;
                if (i.BoostType2 == type && i.BoostAmount2.HasValue) total += i.BoostAmount2.Value;
                if (i.BoostType3 == type && i.BoostAmount3.HasValue) total += i.BoostAmount3.Value;
            }
            return total;
        }

        var equippedInSlot = shopItem.EquipmentSlot.HasValue
            ? currentEquipped.FirstOrDefault(i => i.EquipmentSlot == shopItem.EquipmentSlot)
            : null;

        if (HasBoost(shopItem, FishingBoostType.GeneralRarityBoost) || HasBoost(equippedInSlot, FishingBoostType.GeneralRarityBoost))
        {
            foreach (FishRarity rarity in Enum.GetValues<FishRarity>())
            {
                var cur = currentRarity?.Probabilities.GetValueOrDefault(rarity, 0) ?? 0;
                var next = newRarity?.Probabilities.GetValueOrDefault(rarity, 0) ?? 0;
                AddPercentRow(rows, $"{rarity} catch chance", cur, next);
            }
        }

        if (HasBoost(shopItem, FishingBoostType.StarBoost) || HasBoost(equippedInSlot, FishingBoostType.StarBoost))
        {
            var curBoost = SumBoost(currentEquipped, FishingBoostType.StarBoost);
            var nextBoost = SumBoost(projectedEquipped, FishingBoostType.StarBoost);
            AddPercentRow(rows, "Star boost total", curBoost * 100.0, nextBoost * 100.0);
        }

        if (HasBoost(shopItem, FishingBoostType.WeightBoost) || HasBoost(equippedInSlot, FishingBoostType.WeightBoost))
        {
            var curBoost = SumBoost(currentEquipped, FishingBoostType.WeightBoost);
            var nextBoost = SumBoost(projectedEquipped, FishingBoostType.WeightBoost);
            AddPercentRow(rows, "Avg weight multiplier", (1.0 + curBoost) * 100.0, (1.0 + nextBoost) * 100.0);
        }

        if (HasBoost(shopItem, FishingBoostType.SpecificFishBoost) && shopItem.TargetFishTypeId.HasValue &&
            currentFish != null && newFish != null &&
            currentFish.TryGetValue(shopItem.TargetFishTypeId.Value, out var curTarget) &&
            newFish.TryGetValue(shopItem.TargetFishTypeId.Value, out var newTarget))
        {
            AddPercentRow(rows, $"{curTarget.FishName} catch chance", curTarget.OverallChance, newTarget.OverallChance);
        }

        if (HasBoost(shopItem, FishingBoostType.SpecificCategoryBoost) && !string.IsNullOrWhiteSpace(shopItem.TargetCategory) &&
            currentFish != null && newFish != null)
        {
            var catIds = allFishTypes
                .Where(f => f.Categories.Any(c => string.Equals(c.Category, shopItem.TargetCategory, StringComparison.OrdinalIgnoreCase)))
                .Select(f => f.Id)
                .ToHashSet();

            var curSum = currentFish.Where(kvp => catIds.Contains(kvp.Key)).Sum(kvp => kvp.Value.OverallChance);
            var newSum = newFish.Where(kvp => catIds.Contains(kvp.Key)).Sum(kvp => kvp.Value.OverallChance);
            AddPercentRow(rows, $"{shopItem.TargetCategory} category chance", curSum, newSum);
        }

        return rows;
    }
}
