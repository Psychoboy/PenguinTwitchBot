using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

internal static class FishingAdminHelpers
{
    internal static readonly SemaphoreSlim SettingsWriteLock = new(1, 1);

    internal static FishTypeAdminDto MapFishDto(FishType fish, FishingOverlayDisplaySettings overlayDisplay, IFishingAudioResolver audioResolver)
    {
        var sanitized = SanitizeFileName(fish.Name);
        var customSoundUrl = audioResolver.FindCustomFishAudioUrl(fish.ImageFileName)
            ?? (string.IsNullOrWhiteSpace(sanitized) ? null : audioResolver.FindCustomFishAudioUrlByStem(sanitized));
        var soundKey = GetFishSoundKey(fish);
        double? customVolDb = null;
        if (overlayDisplay.CustomFishSoundVolumesDb.TryGetValue(soundKey, out var v1))
            customVolDb = v1;
        else if (!string.IsNullOrWhiteSpace(sanitized) && overlayDisplay.CustomFishSoundVolumesDb.TryGetValue(sanitized, out var v2))
            customVolDb = v2;

        return new FishTypeAdminDto(
            fish.Id,
            fish.Name,
            (int)fish.Rarity,
            fish.BaseWeight,
            fish.BaseGold,
            fish.ImageFileName,
            string.IsNullOrWhiteSpace(fish.ImageFileName) ? null : FishImageHelper.GetImagePath(fish.ImageFileName, ImageSize.Small),
            string.IsNullOrWhiteSpace(fish.ImageFileName) ? null : FishImageHelper.GetImagePath(fish.ImageFileName, ImageSize.Large),
            customSoundUrl,
            customVolDb,
            fish.Enabled,
            (fish.Categories ?? []).Select(c => c.Category).Where(c => !string.IsNullOrWhiteSpace(c)).ToList(),
            fish.PersonUserId,
            fish.PersonRole,
            (int)fish.PersonOverrides);
    }

    internal static FishingShopItemAdminDto MapShopItemDto(FishingShopItem item) => new(
        item.Id,
        item.Name,
        item.Description ?? string.Empty,
        item.Cost,
        (int)item.BoostType,
        item.BoostAmount,
        item.BoostType2.HasValue ? (int)item.BoostType2.Value : null,
        item.BoostAmount2,
        item.BoostType3.HasValue ? (int)item.BoostType3.Value : null,
        item.BoostAmount3,
        item.TargetFishTypeId,
        item.TargetCategory,
        item.EquipmentSlot.HasValue ? (int)item.EquipmentSlot.Value : null,
        item.MaxUses,
        item.DisableBreaking,
        item.MaxDurability,
        item.DurabilityLossPerUse,
        item.IsAdminOnly,
        item.Enabled);

    internal static FishingFrenzyStateDto MapFrenzyDto(FishingFrenzyState f) => new(
        f.Name,
        f.RarityMultiplier,
        f.TargetCategory,
        f.CategoryBoost,
        f.StartedAtUtc,
        f.EndsAtUtc,
        f.LinkedTournamentId);

    internal static FishingTournamentAdminDto MapTournamentDto(FishingTournament t, List<FishType> allFish)
    {
        var explicitIds = (t.EligibleFish ?? []).Select(f => f.FishTypeId).Distinct().ToList();
        var categories = (t.EligibleCategories ?? []).Select(c => c.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var unionIds = ComputeEligibleFishIds(explicitIds, categories, allFish);

        return new FishingTournamentAdminDto(
            t.Id,
            t.Name,
            t.Description ?? string.Empty,
            (int)t.Status,
            (int)t.PrimaryScoreCategory,
            t.RunDurationMinutes,
            t.StartsAtUtc,
            t.EndsAtUtc,
            t.Enabled,
            t.EntryFeeAmount,
            t.EntryFeePointTypeId,
            explicitIds,
            categories,
            unionIds.Count,
            (t.RewardRules ?? []).Select(r => new FishingTournamentAdminRewardRuleDto(
                r.Id,
                (int)r.ScoreCategory,
                r.TargetFishTypeId,
                r.Placement,
                (int)r.RewardKind,
                r.Points,
                r.EntryFeePercentage,
                r.PointTypeId,
                r.GoldAmount,
                r.Enabled)).ToList());
    }

    internal static HashSet<Guid> ComputeEligibleFishIds(IEnumerable<Guid>? explicitIds, IEnumerable<string>? categories, List<FishType> allFish)
    {
        var ids = new HashSet<Guid>(explicitIds ?? []);
        var catSet = new HashSet<string>(
            (categories ?? []).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()),
            StringComparer.OrdinalIgnoreCase);
        if (ids.Count == 0 && catSet.Count == 0)
        {
            return allFish.Where(f => f.Enabled).Select(f => f.Id).ToHashSet();
        }

        foreach (var fish in allFish)
        {
            if ((fish.Categories ?? []).Any(c => c.Category != null && catSet.Contains(c.Category.Trim())))
            {
                ids.Add(fish.Id);
            }
        }
        return ids;
    }

    internal static string GetFishSoundKey(FishType fish) =>
        !string.IsNullOrWhiteSpace(fish.ImageFileName)
            ? FishImageHelper.GetBaseName(fish.ImageFileName)
            : SanitizeFileName(fish.Name);

    internal static string SanitizeFileName(string fileName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = string.Join("_", (fileName ?? string.Empty).Split(invalid, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        return sanitized.ToLowerInvariant().Replace(" ", "_");
    }
}
