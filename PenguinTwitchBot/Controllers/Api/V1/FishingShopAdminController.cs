using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using static PenguinTwitchBot.Controllers.Api.V1.FishingAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingShopAdminController(
    IFishingShopService shopService,
    IFishingAnalyticsService analyticsService,
    IFishingHelpDataService helpDataService) : ControllerBase
{
    [HttpPost("shop-items")]
    [ProducesResponseType(typeof(FishingShopItemAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingShopItemAdminDto>> CreateShopItem([FromBody] SaveShopItemRequest? request)
    {
        var (item, error) = BuildValidatedShopItem(Guid.NewGuid(), request);
        if (error != null || item == null)
        {
            return Problem(title: "Invalid shop item", detail: error ?? "Invalid shop item.", statusCode: StatusCodes.Status400BadRequest);
        }

        await shopService.AddShopItem(item);
        helpDataService.InvalidateCache();
        return Ok(MapShopItemDto(item));
    }

    [HttpPut("shop-items/{id:guid}")]
    [ProducesResponseType(typeof(FishingShopItemAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingShopItemAdminDto>> UpdateShopItem(Guid id, [FromBody] SaveShopItemRequest? request)
    {
        var existing = await shopService.GetShopItemById(id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Shop item not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var (item, error) = BuildValidatedShopItem(id, request);
        if (error != null || item == null)
        {
            return Problem(title: "Invalid shop item", detail: error ?? "Invalid shop item.", statusCode: StatusCodes.Status400BadRequest);
        }

        item.IsConsumable = existing.IsConsumable;

        await shopService.UpdateShopItem(item);
        helpDataService.InvalidateCache();
        return Ok(MapShopItemDto(item));
    }

    [HttpDelete("shop-items/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteShopItem(Guid id)
    {
        var existing = await shopService.GetShopItemById(id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Shop item not found.", statusCode: StatusCodes.Status404NotFound);
        }

        await shopService.DeleteShopItem(id);
        helpDataService.InvalidateCache();
        return NoContent();
    }

    [HttpPost("shop-items/generate-defaults")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> GenerateDefaultShopItems([FromBody] GenerateDefaultShopItemsRequest? request)
    {
        var count = await shopService.GenerateDefaultShopItems(request?.UpdateExisting ?? false);
        helpDataService.InvalidateCache();
        return Ok(new { count });
    }

    [HttpPost("shop-items/prices/calculate")]
    [ProducesResponseType(typeof(Dictionary<string, int>), StatusCodes.Status200OK)]
    public async Task<ActionResult<Dictionary<string, int>>> CalculateRecommendedPrices([FromBody] CalculatePricesRequest? request)
    {
        var weeks = Math.Clamp(request?.TargetWeeksForEndgame ?? 26, 1, 260);
        var prices = await analyticsService.CalculateRecommendedPricing(weeks);
        return Ok(prices);
    }

    [HttpPost("shop-items/prices/apply")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> ApplyRecommendedPrices([FromBody] ApplyRecommendedPricesRequest? request)
    {
        if (request?.PriceUpdates == null || request.PriceUpdates.Count == 0)
        {
            return Problem(title: "Invalid price update", detail: "At least one item price update is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.PriceUpdates.Any(kv => string.IsNullOrWhiteSpace(kv.Key) || kv.Value < 1))
        {
            return Problem(title: "Invalid price update", detail: "All item names must be non-empty and prices must be at least 1.", statusCode: StatusCodes.Status400BadRequest);
        }

        var updatedCount = await shopService.UpdateShopItemPrices(request.PriceUpdates);
        helpDataService.InvalidateCache();
        return Ok(new { updatedCount });
    }

    [HttpPost("shop-items/prices/multiplier")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> ApplyPriceMultiplier([FromBody] ApplyPriceMultiplierRequest? request)
    {
        if (request == null || !double.IsFinite(request.Multiplier) || request.Multiplier < 0.1 || request.Multiplier > 10.0)
        {
            return Problem(title: "Invalid multiplier", detail: "Multiplier must be between 0.1 and 10.0.", statusCode: StatusCodes.Status400BadRequest);
        }

        EquipmentSlot? slot = null;
        if (request.EquipmentSlot.HasValue)
        {
            if (!Enum.IsDefined(typeof(EquipmentSlot), request.EquipmentSlot.Value))
            {
                return Problem(title: "Invalid slot", detail: "Unknown equipment slot.", statusCode: StatusCodes.Status400BadRequest);
            }
            slot = (EquipmentSlot)request.EquipmentSlot.Value;
        }

        var updatedCount = await shopService.ApplyPriceMultiplier(request.Multiplier, request.PermanentOnly, slot);
        helpDataService.InvalidateCache();
        return Ok(new { updatedCount });
    }

    private static (FishingShopItem? Item, string? Error) BuildValidatedShopItem(Guid id, SaveShopItemRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Name))
            return (null, "Item name is required.");
        if (request.Cost < 1)
            return (null, "Cost must be at least 1.");
        if (!Enum.IsDefined(typeof(FishingBoostType), request.BoostType))
            return (null, "Invalid primary boost type.");
        if (request.BoostType2.HasValue && !Enum.IsDefined(typeof(FishingBoostType), request.BoostType2.Value))
            return (null, "Invalid secondary boost type.");
        if (request.BoostType3.HasValue && !Enum.IsDefined(typeof(FishingBoostType), request.BoostType3.Value))
            return (null, "Invalid tertiary boost type.");
        if (request.EquipmentSlot.HasValue && !Enum.IsDefined(typeof(EquipmentSlot), request.EquipmentSlot.Value))
            return (null, "Invalid equipment slot.");
        if (!double.IsFinite(request.BoostAmount) || request.BoostAmount < -0.8 || request.BoostAmount > 5.0)
            return (null, "Primary boost amount must be between -0.8 and 5.0.");
        if (request.BoostType2.HasValue && (!request.BoostAmount2.HasValue || !double.IsFinite(request.BoostAmount2.Value) || request.BoostAmount2.Value < -0.8 || request.BoostAmount2.Value > 5.0))
            return (null, "Secondary boost amount must be between -0.8 and 5.0.");
        if (request.BoostType3.HasValue && (!request.BoostAmount3.HasValue || !double.IsFinite(request.BoostAmount3.Value) || request.BoostAmount3.Value < -0.8 || request.BoostAmount3.Value > 5.0))
            return (null, "Tertiary boost amount must be between -0.8 and 5.0.");
        if (request.MaxUses.HasValue && request.MaxUses.Value < 1)
            return (null, "Max uses must be at least 1.");
        if (request.MaxDurability.HasValue && request.MaxDurability.Value < 1)
            return (null, "Max durability must be at least 1.");
        if (request.DurabilityLossPerUse.HasValue && (!double.IsFinite(request.DurabilityLossPerUse.Value) || request.DurabilityLossPerUse.Value < 0.01))
            return (null, "Durability loss per use must be at least 0.01.");

        var item = new FishingShopItem
        {
            Id = id,
            Name = request.Name.Trim(),
            Description = (request.Description ?? string.Empty).Trim(),
            Cost = request.Cost,
            BoostType = (FishingBoostType)request.BoostType,
            BoostAmount = Math.Round(request.BoostAmount, 2),
            BoostType2 = request.BoostType2.HasValue ? (FishingBoostType)request.BoostType2.Value : null,
            BoostAmount2 = request.BoostType2.HasValue && request.BoostAmount2.HasValue ? Math.Round(request.BoostAmount2.Value, 2) : null,
            BoostType3 = request.BoostType3.HasValue ? (FishingBoostType)request.BoostType3.Value : null,
            BoostAmount3 = request.BoostType3.HasValue && request.BoostAmount3.HasValue ? Math.Round(request.BoostAmount3.Value, 2) : null,
            TargetFishTypeId = request.TargetFishTypeId,
            TargetCategory = string.IsNullOrWhiteSpace(request.TargetCategory) ? null : request.TargetCategory.Trim(),
            EquipmentSlot = request.EquipmentSlot.HasValue ? (EquipmentSlot)request.EquipmentSlot.Value : null,
            MaxUses = request.MaxUses,
            DisableBreaking = request.DisableBreaking,
            MaxDurability = request.MaxDurability,
            DurabilityLossPerUse = request.MaxDurability.HasValue ? Math.Max(0.01, request.DurabilityLossPerUse ?? 1.0) : null,
            IsAdminOnly = request.IsAdminOnly,
            Enabled = request.Enabled
        };

        FishingValueRules.ClearUnusedShopItemTargets(item);
        if (!FishingValueRules.ValidateShopItemTargets(item, out var targetError))
            return (null, targetError ?? "Invalid target configuration.");

        FishingValueRules.NormalizeShopItem(item);
        return (item, null);
    }
}
