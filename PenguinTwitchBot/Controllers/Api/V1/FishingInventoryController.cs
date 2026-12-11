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
public sealed class FishingInventoryController(
    IFishingService fishingService,
    IFishingShopService shopService,
    IFishingInventoryService inventoryService,
    IFishingAnalyticsService analyticsService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
{
    [HttpGet("inventory")]
    [Authorize]
    [ProducesResponseType(typeof(FishingInventoryStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<FishingInventoryStateDto>> GetInventory()
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return this.MissingIdentityProblem();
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
            .Select(b => MapOwnedItem(b, b.ShopItem, tierMap, fishLookup, repairMultiplier, inventoryService))
            .ToList();

        var equippedBySlotDto = equippedBySlotTask.Result.ToDictionary(
            kvp => kvp.Key.ToString(),
            kvp => MapOwnedItem(kvp.Value, kvp.Value.ShopItem, tierMap, fishLookup, repairMultiplier, inventoryService));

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
            return this.MissingIdentityProblem();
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
        if (string.IsNullOrWhiteSpace(userId)) return this.MissingIdentityProblem();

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
        if (string.IsNullOrWhiteSpace(userId)) return this.MissingIdentityProblem();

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
        if (string.IsNullOrWhiteSpace(userId)) return this.MissingIdentityProblem();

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
        if (string.IsNullOrWhiteSpace(userId)) return this.MissingIdentityProblem();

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
        if (string.IsNullOrWhiteSpace(userId)) return this.MissingIdentityProblem();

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
        if (string.IsNullOrWhiteSpace(userId)) return this.MissingIdentityProblem();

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
        if (string.IsNullOrWhiteSpace(userId)) return this.MissingIdentityProblem();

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
        if (string.IsNullOrWhiteSpace(userId)) return this.MissingIdentityProblem();

        await inventoryService.DeleteLoadout(userId, loadoutId);
        return NoContent();
    }
}
