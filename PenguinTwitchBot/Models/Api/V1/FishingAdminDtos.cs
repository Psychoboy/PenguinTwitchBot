using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;
using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record FishingOptionDto(string Id, string Name);

public sealed record FishTypeAdminDto(
    Guid Id,
    string Name,
    int Rarity,
    double BaseWeight,
    int BaseGold,
    string? ImageFileName,
    string? SmallImageUrl,
    string? LargeImageUrl,
    string? CustomSoundUrl,
    double? CustomSoundVolumeDb,
    bool Enabled,
    List<string> Categories,
    string? PersonUserId = null,
    string? PersonRole = null,
    int PersonOverrides = 0);

public sealed record FishingShopItemAdminDto(
    Guid Id,
    string Name,
    string Description,
    int Cost,
    int BoostType,
    double BoostAmount,
    int? BoostType2,
    double? BoostAmount2,
    int? BoostType3,
    double? BoostAmount3,
    Guid? TargetFishTypeId,
    string? TargetCategory,
    int? EquipmentSlot,
    int? MaxUses,
    bool DisableBreaking,
    int? MaxDurability,
    double? DurabilityLossPerUse,
    bool IsAdminOnly,
    bool Enabled);

public sealed record FishingPlayerGoldDto(
    string UserId,
    string Username,
    int TotalGold,
    string? DisplayName = null);

public sealed record FishingFrenzyStateDto(
    string Name,
    double RarityMultiplier,
    string? TargetCategory,
    double CategoryBoost,
    DateTime StartedAtUtc,
    DateTime EndsAtUtc,
    Guid? LinkedTournamentId);

public sealed record FishingTournamentAdminRewardRuleDto(
    Guid Id,
    int ScoreCategory,
    Guid? TargetFishTypeId,
    int Placement,
    int RewardKind,
    long Points,
    int? EntryFeePercentage,
    Guid PointTypeId,
    long? GoldAmount,
    bool Enabled);

public sealed record FishingTournamentAdminDto(
    Guid Id,
    string Name,
    string Description,
    int Status,
    int PrimaryScoreCategory,
    int RunDurationMinutes,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    bool Enabled,
    long? EntryFeeAmount,
    Guid? EntryFeePointTypeId,
    List<Guid> EligibleFishTypeIds,
    List<string> EligibleCategories,
    int EffectiveEligibleFishCount,
    List<FishingTournamentAdminRewardRuleDto> RewardRules);

public sealed record FishingAdminStateDto(
    string ActiveFishCommandName,
    bool HasConflictingFishActionCommand,
    string OverlayKey,
    List<FishTypeAdminDto> FishTypes,
    List<FishingShopItemAdminDto> ShopItems,
    List<FishingPlayerGoldDto> Players,
    FishingSettings Settings,
    List<FishingCatchRewardRule> CatchRewards,
    List<QuickTournamentRewardEntry> QuickTournamentRewards,
    FishingOverlayDisplaySettings OverlayDisplay,
    FishingMessageSettings Messages,
    FishingMessageSettings DefaultMessages,
    FishingFrenzyStateDto? ActiveFrenzy,
    List<FishingTournamentAdminDto> Tournaments,
    List<FishingOptionDto> PointTypes);

public sealed record SaveFishTypeRequest(
    string Name,
    int Rarity,
    double BaseWeight,
    int BaseGold,
    bool Enabled,
    List<string>? Categories,
    double? CustomSoundVolumeDb);

public sealed record TestCatchRequest(
    string Name,
    int Rarity,
    double BaseWeight,
    int BaseGold,
    string? ImageFileName,
    double? OverrideCustomVolumeDb,
    bool SuppressCustomSound = false);

public sealed record SaveShopItemRequest(
    string Name,
    string? Description,
    int Cost,
    int BoostType,
    double BoostAmount,
    int? BoostType2,
    double? BoostAmount2,
    int? BoostType3,
    double? BoostAmount3,
    Guid? TargetFishTypeId,
    string? TargetCategory,
    int? EquipmentSlot,
    int? MaxUses,
    bool DisableBreaking,
    int? MaxDurability,
    double? DurabilityLossPerUse,
    bool IsAdminOnly,
    bool Enabled);

public sealed record GenerateDefaultShopItemsRequest(bool UpdateExisting = false);

public sealed record CalculatePricesRequest(int TargetWeeksForEndgame = 26);

public sealed record ApplyRecommendedPricesRequest(Dictionary<string, int> PriceUpdates);

public sealed record ApplyPriceMultiplierRequest(
    double Multiplier,
    bool PermanentOnly = true,
    int? EquipmentSlot = null);

public sealed record SaveFishingCoreSettingsRequest(
    bool Enabled,
    bool OnlineOnly,
    bool BoostMode,
    double BoostModeRarityMultiplier,
    int NormalCooldownSeconds,
    int TournamentCooldownSeconds,
    bool AnnounceCooldownInChat,
    bool AnnounceTournamentLeadChanges,
    bool AnnounceTournamentCountdown,
    double LineSnapChance,
    double RodSnapChance,
    double ReelJamChance,
    double TackleBoxLostChance,
    double NetBreakChance,
    double RepairCostMultiplier,
    int RarityUncommonThreshold,
    int RarityRareThreshold,
    int RarityEpicThreshold,
    int RarityLegendaryThreshold,
    int RarityMythicalThreshold,
    double ExtraCatchChance = FishingSettings.DefaultExtraCatchChance,
    double PredatorChance = FishingSettings.DefaultPredatorChance);

public sealed record SaveFishingOverlayRequest(
    int DisplayDurationMs,
    bool EnableCastAnimation,
    int CastAnimationMs,
    bool SoundEnabled,
    double SoundVolume,
    FishingOverlayDisplaySettings OverlayDisplay);

public sealed record StartFrenzyRequest(
    string Name,
    int DurationMinutes,
    double RarityMultiplier = 2.0,
    string? TargetCategory = null);

public sealed record SaveCatchRewardsRequest(List<FishingCatchRewardRule> Rules);

public sealed record SaveQuickTournamentTemplateRequest(List<QuickTournamentRewardEntry> Entries);

public sealed record LaunchQuickTournamentApiRequest(
    string Theme = "Random",
    int DurationMinutes = 10,
    string? CustomName = null,
    int? ScoreCategoryOverride = null,
    bool PairWithFrenzy = true,
    double FrenzyMultiplier = 1.75,
    List<QuickTournamentRewardEntry>? RewardOverrides = null,
    bool ThemeIsCategory = false);

public sealed record QuickTournamentLaunchResultDto(
    FishingTournamentAdminDto Tournament,
    bool FrenzyActivated,
    string? Warning);

public sealed record CloneStartTournamentRequest(int? DurationOverrideMinutes = 10);

public sealed record RunFishingSimulationRequest(
    int Iterations = 100,
    List<Guid>? ShopItemIds = null);

public sealed record FishingSimulationCountItemDto(string Key, int Count);

public sealed record FishingSimulationResultDto(
    int TotalIterations,
    int SuccessfulCatches,
    int FailedAttempts,
    int LineSnapCount,
    int RodSnapCount,
    double SnapFailureRatePercent,
    double AppliedLineSnapChance,
    double AppliedRodSnapChance,
    int TotalGold,
    double SnapReplacementCostTotal,
    double NetGoldAfterSnapCosts,
    double AverageGold,
    double NetAverageGoldPerAttempt,
    double AverageWeight,
    double MinWeight,
    double MaxWeight,
    string HeaviestFish,
    bool BoostModeUsed,
    double BoostModeMultiplier,
    List<string> ItemsUsed,
    List<FishingSimulationCountItemDto> RarityCounts,
    List<FishingSimulationCountItemDto> StarCounts,
    List<FishingSimulationCountItemDto> TopFishCounts);

public sealed record ManagePlayerGoldRequest(
    string UserId,
    string Username,
    string Action,
    int Amount);

public sealed record GivePlayerItemRequest(
    string UserId,
    Guid ShopItemId);

public sealed record PeopleFishStateDto(
    PeopleFishSettings Settings,
    List<PeopleFishPersonDto> People,
    List<PeopleFishLinkSuggestionDto> Suggestions);

public sealed record PeopleFishPersonDto(
    string UserId,
    string Username,
    string DisplayName,
    DateTime LastSeen,
    bool IsMod,
    bool IsVip,
    bool IsSub,
    string? Role,
    string? Exclusion,
    FishTypeAdminDto? Fish);

public sealed record PeopleFishLinkSuggestionDto(Guid FishId, string FishName, string UserId, string DisplayName);

public sealed record PeopleFishSyncRequest(bool RefreshAvatars);

public sealed record PeopleFishSyncResponse(
    PeopleFishSyncResult Result,
    PeopleFishStateDto State);

public sealed record PeopleFishOptOutRequest(string UserId, bool OptedOut);

public sealed record PeopleFishResetRequest(int? Fields);

public sealed record PeopleFishLinkRequest(string UserId);
