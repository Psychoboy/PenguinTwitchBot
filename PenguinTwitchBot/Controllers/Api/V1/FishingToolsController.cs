using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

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

[ApiController]
[Route("api/v1/admin/fishing/tools")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingToolsController(
    IFishingAnalyticsService analyticsService,
    IFishingShopService shopService,
    IFishingHelpDataService helpDataService,
    ImageProcessingService imageProcessor,
    IWebHostEnvironment webHostEnvironment) : ControllerBase
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".webp"];
    private static readonly string[] VariantSuffixes = ["_thumbnail", "_small", "_medium", "_large"];

    [HttpPost("balance-report")]
    [ProducesResponseType(typeof(FishingBalanceReport), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingBalanceReport>> GetBalanceReport([FromBody] BalanceReportRequest? request)
    {
        if (request?.StartDate != null && request.EndDate != null && request.StartDate > request.EndDate)
        {
            return Problem(
                title: "Invalid date range",
                detail: "StartDate cannot be after EndDate.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var report = await analyticsService.AnalyzeGameBalance(request?.StartDate, request?.EndDate);
        return Ok(report);
    }

    [HttpPost("balance-simulate")]
    [ProducesResponseType(typeof(BalanceSimulationResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<BalanceSimulationResult>> SimulateBalance([FromBody] BalanceSimulationScenario? scenario)
    {
        if (scenario == null)
        {
            return Problem(
                title: "Invalid scenario",
                detail: "Simulation scenario payload is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!double.IsFinite(scenario.LineSnapChance) ||
            !double.IsFinite(scenario.RodSnapChance) ||
            !double.IsFinite(scenario.ReelJamChance) ||
            !double.IsFinite(scenario.TackleBoxLostChance) ||
            !double.IsFinite(scenario.NetBreakChance) ||
            !double.IsFinite(scenario.RepairCostMultiplier) ||
            !double.IsFinite(scenario.AttemptsPerSession) ||
            !double.IsFinite(scenario.StreamsPerWeek))
        {
            return Problem(
                title: "Invalid scenario",
                detail: "All simulation numeric parameters must be finite numbers.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var normalized = new BalanceSimulationScenario
        {
            LineSnapChance = Math.Clamp(scenario.LineSnapChance, 0.0, 1.0),
            RodSnapChance = Math.Clamp(scenario.RodSnapChance, 0.0, 1.0),
            ReelJamChance = Math.Clamp(scenario.ReelJamChance, 0.0, 1.0),
            TackleBoxLostChance = Math.Clamp(scenario.TackleBoxLostChance, 0.0, 1.0),
            NetBreakChance = Math.Clamp(scenario.NetBreakChance, 0.0, 1.0),
            RepairCostMultiplier = Math.Clamp(scenario.RepairCostMultiplier, 0.0, 10.0),
            AttemptsPerSession = Math.Clamp(scenario.AttemptsPerSession, 1.0, 500.0),
            StreamsPerWeek = Math.Clamp(scenario.StreamsPerWeek, 0.5, 28.0),
            SelectedLoadoutTier = string.IsNullOrWhiteSpace(scenario.SelectedLoadoutTier) ? "Mid" : scenario.SelectedLoadoutTier.Trim(),
            CustomShopItemIds = scenario.CustomShopItemIds ?? []
        };

        var result = await analyticsService.SimulateScenario(normalized);
        return Ok(result);
    }

    [HttpPost("pricing/preview")]
    [ProducesResponseType(typeof(PricingPreviewResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PricingPreviewResponseDto>> PreviewPricing([FromBody] PricingPreviewRequest? request)
    {
        var weeks = Math.Clamp(request?.TargetWeeksForEndgame ?? 26, 4, 52);
        var recommended = await analyticsService.CalculateRecommendedPricing(weeks);
        var allItems = await shopService.GetAllShopItems();

        var previewRows = allItems
            .Where(i => !i.MaxUses.HasValue &&
                        i.EquipmentSlot.HasValue &&
                        i.EquipmentSlot != EquipmentSlot.Bait &&
                        i.EquipmentSlot != EquipmentSlot.Lure &&
                        recommended.ContainsKey(i.Name))
            .OrderBy(i => i.EquipmentSlot!.Value)
            .ThenBy(i => i.Cost)
            .Select(i =>
            {
                var rec = recommended[i.Name];
                return new PricingPreviewItemDto(
                    i.Name,
                    i.EquipmentSlot!.Value.ToString(),
                    i.Cost,
                    rec,
                    rec - i.Cost);
            })
            .ToList();

        return Ok(new PricingPreviewResponseDto(weeks, previewRows.ToDictionary(r => r.ItemName, r => r.RecommendedPrice, StringComparer.OrdinalIgnoreCase), previewRows));
    }

    [HttpPost("pricing/apply")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> ApplyPricing([FromBody] ApplyPricingRequest? request)
    {
        if (request?.PriceUpdates == null || request.PriceUpdates.Count == 0)
        {
            return Problem(
                title: "Invalid price update",
                detail: "PriceUpdates must contain at least one item.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.PriceUpdates.Any(kv => string.IsNullOrWhiteSpace(kv.Key) || kv.Value < 1))
        {
            return Problem(
                title: "Invalid price update",
                detail: "All item names must be non-empty and prices must be at least 1.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var updatedCount = await shopService.UpdateShopItemPrices(request.PriceUpdates);
        helpDataService.InvalidateCache();
        return Ok(new { updatedCount });
    }

    [HttpGet("images/stats")]
    [ProducesResponseType(typeof(FishingImageStatsDto), StatusCodes.Status200OK)]
    public ActionResult<FishingImageStatsDto> GetImageStats()
    {
        return Ok(ComputeImageStats());
    }

    [HttpPost("images/process-all")]
    [ProducesResponseType(typeof(BatchImageProcessResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BatchImageProcessResponseDto>> ProcessAllImages()
    {
        var fishesPath = GetFishesPath();
        Directory.CreateDirectory(fishesPath);

        var result = await imageProcessor.BatchProcessImagesAsync(fishesPath, fishesPath);
        var processed = result.ProcessedImages
            .Select(img => new ProcessedImageSummaryDto(
                Path.GetFileName(img.SourceFile),
                img.Result.OriginalWidth,
                img.Result.OriginalHeight,
                img.Result.ProcessedFiles.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList()))
            .ToList();

        var failed = result.FailedImages
            .Select(f => new FailedImageDto(Path.GetFileName(f.FilePath), f.Error))
            .ToList();

        return Ok(new BatchImageProcessResponseDto(
            result.ProcessedCount,
            result.FailedCount,
            processed,
            failed,
            ComputeImageStats()));
    }

    private string GetFishesPath() => Path.Combine(webHostEnvironment.WebRootPath, "fishes");

    private FishingImageStatsDto ComputeImageStats()
    {
        var fishesPath = GetFishesPath();
        if (!Directory.Exists(fishesPath))
        {
            return new FishingImageStatsDto("wwwroot/fishes", 0, 0);
        }

        var files = Directory.GetFiles(fishesPath);
        var originalCount = files.Count(file =>
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (!ImageExtensions.Contains(ext)) return false;
            var name = Path.GetFileNameWithoutExtension(file);
            return !VariantSuffixes.Any(s => name.Contains(s, StringComparison.OrdinalIgnoreCase));
        });

        return new FishingImageStatsDto("wwwroot/fishes", files.Length, originalCount);
    }
}
