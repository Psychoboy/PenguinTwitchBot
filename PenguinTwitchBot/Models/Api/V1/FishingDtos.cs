using PenguinTwitchBot.Bot.Commands.Fishing;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record FishingActiveFrenzyDto(
    string Name,
    string BonusSummary);

public sealed record FishingStatusDto(
    bool FeatureEnabled,
    bool FishingEnabled,
    bool FishingCanCast,
    int CastCooldownRemaining,
    int UserGold,
    int RepairCost,
    bool HasBrokenGear,
    int ActiveTournamentCount,
    FishingActiveFrenzyDto? ActiveFrenzy);

public sealed record FishingFishTypeDto(
    Guid Id,
    string Name,
    string Rarity,
    int RarityValue,
    double BaseWeight,
    string? ThumbnailUrl,
    string? MediumImageUrl,
    IReadOnlyList<string> Categories,
    bool IsPerson = false);

public sealed record FishingDexGroupDto(string Category, int CaughtCount, int TotalCount);

public sealed record FishingCatchRowDto(
    string UserId,
    string Username,
    Guid FishTypeId,
    string FishName,
    string FishRarity,
    string? ThumbnailUrl,
    int Stars,
    double Weight,
    int GoldEarned,
    DateTime CaughtAtUtc);

public sealed record FishingGoldLeaderDto(
    int Rank,
    string Name,
    decimal Amount);

public sealed record FishingSnapLossLeaderDto(
    int Rank,
    string Name,
    decimal TotalGoldLost,
    int TotalItemsLost,
    int SnapCount);

public sealed record FishingDexSummaryDto(
    int CaughtSpeciesCount,
    int TotalSpeciesCount,
    double CompletionPercent,
    int TotalCatches,
    int TotalGold,
    string? BestCatchFishName,
    int BestCatchStars,
    int BestCatchGold,
    IReadOnlyList<FishingDexGroupDto> PeopleGroups);

public sealed record FishingDexEntryDto(
    FishingFishTypeDto Fish,
    bool HasCaught,
    int CatchCount,
    FishingCatchRowDto? UserBest);

public sealed record FishingDexDto(
    int CaughtCount,
    int TotalCount,
    int CompletionPercent,
    IReadOnlyList<FishingDexEntryDto> Entries,
    IReadOnlyList<FishingDexGroupDto> PeopleGroups);

public sealed record FishingLeaderboardOverviewDto(
    bool FeatureEnabled,
    FishingDexSummaryDto? MyDexSummary,
    IReadOnlyList<FishingFishTypeDto> FishTypesWithCatches,
    Guid? SelectedFishTypeId,
    IReadOnlyList<FishingCatchRowDto> SelectedFishTopCatches,
    IReadOnlyList<FishingCatchRowDto> ValuableCatches,
    IReadOnlyList<FishingGoldLeaderDto> GoldLeaderboard,
    IReadOnlyList<FishingSnapLossLeaderDto> SnapLossLeaderboard,
    IReadOnlyList<FishingCatchRowDto> RecentCatches,
    FishingDexDto? Dex);

public sealed record FishingFishTopCatchesDto(
    FishingFishTypeDto? FishType,
    IReadOnlyList<FishingCatchRowDto> Catches);

public sealed record FishingTournamentStandingDto(
    int Rank,
    string Username,
    double Score,
    int CatchCount);

public sealed record FishingTournamentRewardRuleDto(
    Guid Id,
    int Placement,
    string Label,
    bool Enabled,
    string? HolderUsername,
    double? HolderScore);

public sealed record FishingTournamentDto(
    Guid Id,
    string Name,
    string? Description,
    string Status,
    string PrimaryScoreCategory,
    IReadOnlyList<string> EligibleFishNames,
    IReadOnlyList<FishingTournamentStandingDto> Standings,
    IReadOnlyList<FishingTournamentRewardRuleDto> RewardRules,
    long? EntryFeeAmount,
    string? EntryFeePointTypeName,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc);

public sealed record FishingTournamentsResponseDto(
    bool FeatureEnabled,
    IReadOnlyList<FishingTournamentDto> CurrentTournaments,
    IReadOnlyList<FishingTournamentDto> PastTournaments);

public sealed record FishingHelpResponseDto(
    bool FeatureEnabled,
    string FishCommandName,
    FishingHelpData Data);

public sealed record FishingBoostEffectDto(
    string BoostType,
    string BoostTypeDisplay,
    double Amount,
    string FormattedPercent);

public sealed record FishingShopItemDto(
    Guid Id,
    string Name,
    string? Description,
    int Cost,
    string? EquipmentSlot,
    string Tier,
    int TierValue,
    bool IsConsumable,
    int? MaxUses,
    double? MaxDurability,
    double? DurabilityLossPerUse,
    bool DisableBreaking,
    Guid? TargetFishTypeId,
    string? TargetFishName,
    string? TargetCategory,
    IReadOnlyList<FishingBoostEffectDto> Boosts);

public sealed record FishingOwnedItemDto(
    Guid Id,
    Guid ShopItemId,
    string Name,
    string? Description,
    string? EquipmentSlot,
    string Tier,
    int TierValue,
    bool IsEquipped,
    bool IsBroken,
    int RemainingUses,
    int? MaxUses,
    double? CurrentDurability,
    double? MaxDurability,
    bool DisableBreaking,
    string? TargetFishName,
    string? TargetCategory,
    DateTime PurchasedAtUtc,
    bool CanSell,
    int SellPrice,
    int RepairCost,
    IReadOnlyList<FishingBoostEffectDto> Boosts);

public sealed record FishingLoadoutDto(
    Guid Id,
    string Name);

public sealed record FishingShopStateDto(
    bool FeatureEnabled,
    int UserGold,
    double RepairCostMultiplier,
    IReadOnlyList<FishingShopItemDto> Items,
    IReadOnlyList<FishingOwnedItemDto> OwnedItems,
    IReadOnlyList<Guid> EquippedItemIds);

public sealed record FishingInventoryStateDto(
    bool FeatureEnabled,
    int UserGold,
    double RepairCostMultiplier,
    IReadOnlyList<string> AllSlots,
    Dictionary<string, FishingOwnedItemDto> EquippedBySlot,
    IReadOnlyList<FishingOwnedItemDto> AllItems,
    IReadOnlyList<FishingLoadoutDto> Loadouts,
    IReadOnlyList<Guid> EquippedItemIds);

public sealed record FishingComparisonRowDto(
    string Metric,
    string CurrentDisplay,
    string NewDisplay,
    string DiffDisplay,
    double DiffValue);

public sealed record FishingItemPreviewDto(
    FishingShopItemDto ShopItem,
    IReadOnlyList<FishingComparisonRowDto> ComparisonRows);

public sealed record FishingRarityChanceDto(
    string Rarity,
    double Chance);

public sealed record FishingTopFishChanceDto(
    Guid FishTypeId,
    string FishName,
    string Rarity,
    double OverallChance,
    double ExpectedAttemptsForOneCatch);

public sealed record FishingCatchRatesDto(
    bool BoostModeActive,
    double BoostModeMultiplier,
    IReadOnlyList<FishingRarityChanceDto> RarityProbabilities,
    IReadOnlyList<string> ItemsEquipped,
    IReadOnlyList<FishingTopFishChanceDto> TopFish);

public sealed record PurchaseFishingItemRequest(
    int Quantity = 1,
    bool EquipImmediately = false);

public sealed record SaveFishingLoadoutRequest(
    string Name);

public sealed record FishingActionResultDto(
    bool Success,
    string Message,
    int? GoldCharged = null);
