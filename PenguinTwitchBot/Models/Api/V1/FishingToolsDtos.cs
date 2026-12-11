namespace PenguinTwitchBot.Models.Api.V1;

public sealed record BalanceReportRequest(DateTime? StartDate = null, DateTime? EndDate = null);

public sealed record PricingPreviewRequest(int TargetWeeksForEndgame = 26);

public sealed record PricingPreviewItemDto(
    string ItemName,
    string Slot,
    int CurrentPrice,
    int RecommendedPrice,
    int Delta);

public sealed record PricingPreviewResponseDto(
    int TargetWeeksForEndgame,
    Dictionary<string, int> RecommendedPrices,
    List<PricingPreviewItemDto> Items);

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
