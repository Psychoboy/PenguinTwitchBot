using System.ComponentModel.DataAnnotations;

namespace PenguinTwitchBot.Database.Bot.Models.Fishing
{
    public class FishingShopItem
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Cost { get; set; } = 100;

        // Primary boost
        public FishingBoostType BoostType { get; set; } = FishingBoostType.GeneralRarityBoost;
        public double BoostAmount { get; set; } = 0.05;

        // Additional boosts (for multi-stat items like Tackle Boxes)
        public FishingBoostType? BoostType2 { get; set; }
        public double? BoostAmount2 { get; set; }
        public FishingBoostType? BoostType3 { get; set; }
        public double? BoostAmount3 { get; set; }

        public Guid? TargetFishTypeId { get; set; }
        public virtual FishType? TargetFishType { get; set; }

        [MaxLength(128)]
        public string? TargetCategory { get; set; }
        public bool Enabled { get; set; } = true;

        // Equipment and usage properties
        public EquipmentSlot? EquipmentSlot { get; set; }
        public int? MaxUses { get; set; } // null = unlimited uses
        public bool IsConsumable { get; set; } = false; // If true, item is removed after uses expire
        public bool IsAdminOnly { get; set; } = false; // If true, item is not shown in shop and can only be given by admins
        public bool DisableBreaking { get; set; } = false; // If true, item does not break or jam in accidents
        public int? MaxDurability { get; set; } // null = infinite durability
        public double? DurabilityLossPerUse { get; set; } // Durability consumed per fishing catch
    }

    public enum EquipmentTier
    {
        Entry,      // Starter equipment (~2 weeks, =105g)
        Mid,        // Mid-tier equipment (~6 weeks, =270g)
        High,       // High-tier equipment (~12 weeks, =660g)
        Top,        // Top-tier equipment (~26 weeks, >660g)
        Consumable  // Consumable items (no tier)
    }

    public enum FishingBoostType
    {
        GeneralRarityBoost,
        SpecificFishBoost,
        WeightBoost,
        StarBoost,
        SpecificCategoryBoost,
        ExtraCatchChance,
        PredatorChance
    }

    public enum EquipmentSlot
    {
        Rod,        // Main fishing rod - General Rarity Boost
        Reel,       // Fishing reel - Star Boost (precision/control)
        Line,       // Fishing line - Weight Boost (strength)
        Hook,       // Fish hook - Star Boost (quality)
        Bait,       // Consumable bait - Specific Fish targeting
        Lure,       // Consumable lure - Specific Fish + General Rarity
        TackleBox,  // Permanent accessory - Multiple small boosts
        Net,        // Permanent accessory - Weight bonus
        Special     // Reserved for special event items
    }
}
