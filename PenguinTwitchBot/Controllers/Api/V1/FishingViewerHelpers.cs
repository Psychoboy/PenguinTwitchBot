using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

internal static class FishingViewerHelpers
{
    internal static ActionResult MissingIdentityProblem(this ControllerBase controller) =>
        controller.Problem(
            title: "Unauthorized",
            detail: "Unable to resolve your Twitch user identity.",
            statusCode: StatusCodes.Status401Unauthorized);

    internal static FishingOwnedItemDto MapOwnedItem(
        UserFishingBoost boost,
        FishingShopItem? shopItem,
        Dictionary<Guid, EquipmentTier> tierMap,
        Dictionary<Guid, string> fishLookup,
        double repairCostMultiplier,
        IFishingInventoryService inventoryService)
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

    internal static List<FishingBoostEffectDto> MapBoosts(FishingShopItem item)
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

    internal static string GetBoostTypeDisplay(FishingBoostType boostType) => boostType switch
    {
        FishingBoostType.GeneralRarityBoost => "Rarity Boost",
        FishingBoostType.SpecificFishBoost => "Fish-Specific",
        FishingBoostType.SpecificCategoryBoost => "Category-Specific",
        FishingBoostType.WeightBoost => "Weight Boost",
        FishingBoostType.StarBoost => "Star Boost",
        FishingBoostType.ExtraCatchChance => "Extra Catch",
        FishingBoostType.PredatorChance => "Predator",
        _ => boostType.ToString()
    };
}
