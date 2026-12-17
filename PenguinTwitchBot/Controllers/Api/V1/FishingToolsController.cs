using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing/tools")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingToolsController(
    IFishingAnalyticsService analyticsService,
    IFishingHabitsService habitsService,
    IFishingShopService shopService,
    IFishingHelpDataService helpDataService,
    ImageProcessingService imageProcessor,
    IWebHostEnvironment webHostEnvironment) : ControllerBase
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".webp"];
    private static readonly string[] VariantSuffixes = ["_thumbnail", "_small", "_medium", "_large"];

    [HttpGet("checkup")]
    [ProducesResponseType(typeof(FishingCheckup), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingCheckup>> GetCheckup() => Ok(await analyticsService.GetCheckup());

    [HttpPost("what-if")]
    [ProducesResponseType(typeof(FishingWhatIf), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingWhatIf>> TryOdds([FromBody] FishingWhatIfRequest request) => Ok(await analyticsService.TryOdds(request.Odds));

    [HttpGet("pricing/settings")]
    [ProducesResponseType(typeof(FishingPricingSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingPricingSettingsDto>> GetPricingSettings() =>
        Ok(new FishingPricingSettingsDto(await habitsService.GetPricingSettings(), await habitsService.GetSavedHabits()));

    [HttpPost("pricing/save-habits")]
    [ProducesResponseType(typeof(FishingHabits), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingHabits>> SaveHabits()
    {
        var habits = await habitsService.SaveHabits();
        return habits != null
            ? Ok(habits)
            : Problem(
                title: "Nothing to save",
                detail: "Nobody has fished in the chosen number of days.",
                statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpPost("pricing/preview")]
    [ProducesResponseType(typeof(PricingPreviewResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PricingPreviewResponseDto>> PreviewPricing([FromBody] FishingPricingSettings? request)
    {
        var settings = (request ?? await habitsService.GetPricingSettings()).Normalize();
        await habitsService.SavePricingSettings(settings);
        var plan = await analyticsService.PlanPricing(settings);
        var recommended = plan.Prices;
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

        return Ok(new PricingPreviewResponseDto(
            plan.Settings,
            plan.HabitsSource.ToString(),
            plan.Habits,
            plan.BonusTimePercent,
            previewRows.ToDictionary(r => r.ItemName, r => r.RecommendedPrice, StringComparer.OrdinalIgnoreCase),
            previewRows,
            plan.Sets));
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
