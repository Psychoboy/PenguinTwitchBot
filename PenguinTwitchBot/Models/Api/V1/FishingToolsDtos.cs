using PenguinTwitchBot.Bot.Commands.Fishing;

namespace PenguinTwitchBot.Models.Api.V1;

/// <param name="Odds">Null uses the current settings.</param>
public sealed record FishingWhatIfRequest(FishingOdds? Odds);

public sealed record FishingPricingSettingsDto(FishingPricingSettings Settings, FishingHabits? SavedHabits);

public sealed record PricingPreviewItemDto(
    string ItemName,
    string Slot,
    int CurrentPrice,
    int RecommendedPrice,
    int Delta);

public sealed record PricingPreviewResponseDto(
    FishingPricingSettings Settings,
    string HabitsSource,
    FishingHabits Habits,
    double BonusTimePercent,
    Dictionary<string, int> RecommendedPrices,
    List<PricingPreviewItemDto> Items,
    List<FishingSetPlan> Sets);

public sealed record ApplyPricingRequest(Dictionary<string, int> PriceUpdates);

public sealed record FishingImageStatsDto(
    string DirectoryPath,
    int TotalFiles,
    int OriginalImageCount);

public sealed record ProcessedImageSummaryDto(
    string FileName,
    int OriginalWidth,
    int OriginalHeight,
    List<string> CreatedVariants);

public sealed record FailedImageDto(string FileName, string Error);

public sealed record BatchImageProcessResponseDto(
    int ProcessedCount,
    int FailedCount,
    List<ProcessedImageSummaryDto> ProcessedImages,
    List<FailedImageDto> FailedImages,
    FishingImageStatsDto Stats);
