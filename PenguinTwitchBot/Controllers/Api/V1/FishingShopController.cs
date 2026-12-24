using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;
using static PenguinTwitchBot.Controllers.Api.V1.FishingViewerHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/fishing")]
[Produces("application/json")]
public sealed class FishingShopController(
    IFishingService fishingService,
    IFishingShopService shopService,
    IFishingInventoryService inventoryService,
    IFishingAnalyticsService analyticsService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
{
    [HttpGet("shop")]
    [Authorize]
    [ProducesResponseType(typeof(FishingShopStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<FishingShopStateDto>> GetShop()
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return this.MissingIdentityProblem();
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
                return MapOwnedItem(b, shopItem, tierMap, fishLookup, repairMultiplier, inventoryService);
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
            return this.MissingIdentityProblem();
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
            return this.MissingIdentityProblem();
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
            .Where(b => b.IsEquipped && !b.IsBroken)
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
            fishTypesTask.Result,
            settingsTask.Result);

        return Ok(new FishingItemPreviewDto(MapShopItem(shopItem, tierMap, fishLookup), rows));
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

    private static List<FishingComparisonRowDto> BuildPreviewComparisonRows(
        FishingShopItem shopItem,
        List<FishingShopItem> currentEquipped,
        List<FishingShopItem> projectedEquipped,
        RarityProbability? currentRarity,
        RarityProbability? newRarity,
        Dictionary<Guid, FishProbability>? currentFish,
        Dictionary<Guid, FishProbability>? newFish,
        List<FishType> allFishTypes,
        FishingSettings? settings)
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

        void AddEventRow(FishingBoostType type, string metric, double baseChance)
        {
            if (!HasBoost(shopItem, type) && !HasBoost(equippedInSlot, type)) return;
            var cur = Math.Clamp(baseChance + SumBoost(currentEquipped, type), 0, 1);
            var next = Math.Clamp(baseChance + SumBoost(projectedEquipped, type), 0, 1);
            AddPercentRow(rows, metric, cur * 100.0, next * 100.0);
        }

        AddEventRow(FishingBoostType.ExtraCatchChance, "Extra catch chance", settings?.ExtraCatchChance ?? FishingSettings.DefaultExtraCatchChance);
        AddEventRow(FishingBoostType.PredatorChance, "Predator chance", settings?.PredatorChance ?? FishingSettings.DefaultPredatorChance);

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
