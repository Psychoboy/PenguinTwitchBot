using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;
using System.Text.Json;

namespace PenguinTwitchBot.Controllers.Api.V1;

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
    List<string> Categories);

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
    int TotalGold);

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
    int RarityMythicalThreshold);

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

[ApiController]
[Route("api/v1/admin/fishing")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingAdminController(
    IFishingService fishingService,
    IFishingShopService shopService,
    IFishingInventoryService inventoryService,
    IFishingAnalyticsService analyticsService,
    IFishingHelpDataService helpDataService,
    IFishingOverlayDisplaySettingsService overlayDisplaySettingsService,
    IFishingAudioResolver audioResolver,
    IFishingFrenzyService frenzyService,
    IFishingMessageSettingsService messageSettingsService,
    IPointsSystem pointsSystem,
    IOverlaySecurityService overlaySecurityService,
    IWebSocketMessenger webSocketMessenger,
    IServiceBackbone serviceBackbone,
    ICommandHandler commandHandler,
    IActionCommandService actionCommandService,
    ImageProcessingService imageProcessor,
    IWebHostEnvironment webHostEnvironment,
    ILogger<FishingAdminController> logger) : ControllerBase
{
    private const long MaxUploadBytes = 10 * 1024 * 1024;
    private static readonly string[] AllowedImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".webp"];
    private static readonly string[] AllowedSoundExtensions = [".mp3", ".wav", ".ogg", ".webm"];
    private static readonly SemaphoreSlim SettingsWriteLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(FishingAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingAdminStateDto>> GetState()
    {
        return Ok(await BuildStateAsync());
    }

    // =========================================================================
    // FISH TYPES
    // =========================================================================

    [HttpPost("fish")]
    [ProducesResponseType(typeof(FishTypeAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishTypeAdminDto>> CreateFish([FromBody] SaveFishTypeRequest? request)
    {
        var validationError = ValidateFishRequest(request);
        if (validationError != null)
        {
            return Problem(title: "Invalid fish type", detail: validationError, statusCode: StatusCodes.Status400BadRequest);
        }

        var fish = new FishType
        {
            Id = Guid.NewGuid(),
            Name = request!.Name.Trim(),
            Rarity = (FishRarity)request.Rarity,
            BaseWeight = Math.Round(Math.Max(0.0, request.BaseWeight), 2),
            BaseGold = Math.Max(1, request.BaseGold),
            Enabled = request.Enabled,
            Categories = NormalizeCategories(request.Categories)
                .Select(c => new FishCategory { Id = Guid.NewGuid(), Category = c })
                .ToList()
        };

        await fishingService.AddFishType(fish);
        helpDataService.InvalidateCache();
        await UpdateCustomFishSoundVolumeSafeAsync(fish, request.CustomSoundVolumeDb);

        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        return Ok(MapFishDto(fish, overlayDisplay));
    }

    [HttpPut("fish/{id:guid}")]
    [ProducesResponseType(typeof(FishTypeAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishTypeAdminDto>> UpdateFish(Guid id, [FromBody] SaveFishTypeRequest? request)
    {
        var validationError = ValidateFishRequest(request);
        if (validationError != null)
        {
            return Problem(title: "Invalid fish type", detail: validationError, statusCode: StatusCodes.Status400BadRequest);
        }

        var existing = await fishingService.GetFishTypeById(id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Fish type not found.", statusCode: StatusCodes.Status404NotFound);
        }

        existing.Name = request!.Name.Trim();
        existing.Rarity = (FishRarity)request.Rarity;
        existing.BaseWeight = Math.Round(Math.Max(0.0, request.BaseWeight), 2);
        existing.BaseGold = Math.Max(1, request.BaseGold);
        existing.Enabled = request.Enabled;
        existing.Categories = NormalizeCategories(request.Categories)
            .Select(c => new FishCategory { Id = Guid.NewGuid(), FishTypeId = existing.Id, Category = c })
            .ToList();

        await fishingService.UpdateFishType(existing);
        helpDataService.InvalidateCache();
        await UpdateCustomFishSoundVolumeSafeAsync(existing, request.CustomSoundVolumeDb);

        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        return Ok(MapFishDto(existing, overlayDisplay));
    }

    [HttpDelete("fish/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteFish(Guid id)
    {
        var existing = await fishingService.GetFishTypeById(id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Fish type not found.", statusCode: StatusCodes.Status404NotFound);
        }

        await fishingService.DeleteFishType(id);
        helpDataService.InvalidateCache();
        return NoContent();
    }

    [HttpPost("fish/{id:guid}/image")]
    [RequestSizeLimit(MaxUploadBytes)]
    [ProducesResponseType(typeof(FishTypeAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishTypeAdminDto>> UploadFishImage(Guid id, IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "Invalid upload", detail: "An image file is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (file.Length > MaxUploadBytes)
        {
            return Problem(title: "File too large", detail: "Image file must be 10 MB or smaller.", statusCode: StatusCodes.Status400BadRequest);
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(ext))
        {
            return Problem(title: "Unsupported file type", detail: "Supported image formats: .png, .jpg, .jpeg, .gif, .webp.", statusCode: StatusCodes.Status400BadRequest);
        }

        var fish = await fishingService.GetFishTypeById(id);
        if (fish == null)
        {
            return Problem(title: "Not found", detail: "Fish type not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var fishesPath = GetFishesDirectory();
        Directory.CreateDirectory(fishesPath);
        var otherFishKeys = await GetOtherFishMediaKeysAsync(fish.Id);

        // Custom audio and its volume override are keyed by the image stem, so keep it unless another fish shares it.
        var oldBase = string.IsNullOrEmpty(fish.ImageFileName) ? null : FishImageHelper.GetBaseName(fish.ImageFileName);
        var baseFileName = !string.IsNullOrWhiteSpace(oldBase) && !otherFishKeys.Contains(oldBase)
            ? oldBase
            : BuildUniqueMediaKey(fish, otherFishKeys);

        var stagingPath = Path.Combine(fishesPath, $".staging-{Guid.NewGuid():N}");
        ImageProcessingResult processed;
        try
        {
            await using (var stream = file.OpenReadStream())
            {
                processed = await imageProcessor.ProcessImageAsync(stream, stagingPath, baseFileName);
            }

            foreach (var stagedName in processed.ProcessedFiles.Values.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                System.IO.File.Move(Path.Combine(stagingPath, stagedName), Path.Combine(fishesPath, stagedName), overwrite: true);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Fish image upload for {FishId} could not be processed.", fish.Id);
            return Problem(title: "Invalid image", detail: "The image could not be processed. Make sure it is a valid image file.", statusCode: StatusCodes.Status400BadRequest);
        }
        finally
        {
            TryDeleteDirectory(stagingPath);
        }

        fish.ImageFileName = processed.ProcessedFiles.TryGetValue("original", out var orig)
            ? orig
            : processed.ProcessedFiles.TryGetValue("medium", out var med)
                ? med
                : $"{baseFileName}.webp";

        await fishingService.UpdateFishType(fish);
        helpDataService.InvalidateCache();

        if (!string.IsNullOrWhiteSpace(oldBase) &&
            !string.Equals(oldBase, baseFileName, StringComparison.OrdinalIgnoreCase) &&
            !otherFishKeys.Contains(oldBase))
        {
            imageProcessor.DeleteImageAndVariants(fishesPath, oldBase);
        }

        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        return Ok(MapFishDto(fish, overlayDisplay));
    }

    [HttpPost("fish/{id:guid}/sound")]
    [RequestSizeLimit(MaxUploadBytes)]
    [ProducesResponseType(typeof(FishTypeAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishTypeAdminDto>> UploadFishSound(Guid id, IFormFile? file, [FromForm] double? volumeDb)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "Invalid upload", detail: "An audio file is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (file.Length > MaxUploadBytes)
        {
            return Problem(title: "File too large", detail: "Audio file must be 10 MB or smaller.", statusCode: StatusCodes.Status400BadRequest);
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedSoundExtensions.Contains(ext))
        {
            return Problem(title: "Unsupported file type", detail: "Supported audio formats: .mp3, .wav, .ogg, .webm.", statusCode: StatusCodes.Status400BadRequest);
        }

        var fish = await fishingService.GetFishTypeById(id);
        if (fish == null)
        {
            return Problem(title: "Not found", detail: "Fish type not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var soundKey = GetFishSoundKey(fish);
        if (string.IsNullOrWhiteSpace(soundKey))
        {
            return Problem(title: "Invalid fish name", detail: "This fish's name does not produce a usable file name. Rename it or upload an image first.", statusCode: StatusCodes.Status400BadRequest);
        }

        var otherFishKeys = await GetOtherFishMediaKeysAsync(fish.Id);
        if (otherFishKeys.Contains(soundKey))
        {
            return Problem(
                title: "File name in use",
                detail: "Another fish uses the same media file name. Upload an image for this fish (which assigns a unique file name) or rename it before adding a sound.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var fishesPath = GetFishesDirectory();
        Directory.CreateDirectory(fishesPath);

        var tempPath = Path.Combine(fishesPath, $".{Guid.NewGuid():N}.upload.tmp");
        try
        {
            await using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await file.CopyToAsync(fs);
            }

            DeleteExistingSoundFiles(fishesPath, soundKey);
            System.IO.File.Move(tempPath, Path.Combine(fishesPath, $"{soundKey}{ext}"), overwrite: true);
        }
        finally
        {
            if (System.IO.File.Exists(tempPath))
            {
                System.IO.File.Delete(tempPath);
            }
        }

        if (volumeDb.HasValue && double.IsFinite(volumeDb.Value))
        {
            await UpdateCustomFishSoundVolumeSafeAsync(fish, Math.Clamp(volumeDb.Value, -100.0, 0.0));
        }
        audioResolver.InvalidateCache();

        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        return Ok(MapFishDto(fish, overlayDisplay));
    }

    [HttpDelete("fish/{id:guid}/sound")]
    [ProducesResponseType(typeof(FishTypeAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishTypeAdminDto>> DeleteFishSound(Guid id)
    {
        var fish = await fishingService.GetFishTypeById(id);
        if (fish == null)
        {
            return Problem(title: "Not found", detail: "Fish type not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var fishesPath = GetFishesDirectory();
        var soundKey = GetFishSoundKey(fish);
        DeleteExistingSoundFiles(fishesPath, soundKey);
        var sanitized = SanitizeFileName(fish.Name);
        if (!string.IsNullOrWhiteSpace(sanitized) && !string.Equals(sanitized, soundKey, StringComparison.OrdinalIgnoreCase))
        {
            DeleteExistingSoundFiles(fishesPath, sanitized);
        }

        FishingOverlayDisplaySettings overlayDisplay;
        await SettingsWriteLock.WaitAsync();
        try
        {
            overlayDisplay = await overlayDisplaySettingsService.GetAsync();
            if (overlayDisplay.CustomFishSoundVolumesDb.Remove(soundKey) |
                (!string.IsNullOrWhiteSpace(sanitized) && overlayDisplay.CustomFishSoundVolumesDb.Remove(sanitized)))
            {
                await overlayDisplaySettingsService.SaveAsync(overlayDisplay);
            }
        }
        finally
        {
            SettingsWriteLock.Release();
        }
        audioResolver.InvalidateCache();

        return Ok(MapFishDto(fish, overlayDisplay));
    }

    [HttpPost("fish/sync-rarities")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> SyncFishRarities()
    {
        var updatedCount = await fishingService.SyncAllFishRarities();
        if (updatedCount > 0)
        {
            helpDataService.InvalidateCache();
        }
        return Ok(new { updatedCount });
    }

    // =========================================================================
    // SHOP ITEMS & PRICING
    // =========================================================================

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
        var weeks = Math.Clamp(request?.TargetWeeksForEndgame ?? 26, 4, 52);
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

    // =========================================================================
    // SETTINGS, OVERLAY, FRENZY, REWARDS, & MESSAGES
    // =========================================================================

    [HttpPut("settings")]
    [ProducesResponseType(typeof(FishingSettings), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingSettings>> SaveCoreSettings(
        [FromBody] SaveFishingCoreSettingsRequest? request,
        CancellationToken cancellationToken)
    {
        if (request == null)
        {
            return Problem(title: "Invalid settings", detail: "Settings payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.RarityUncommonThreshold < 1 ||
            request.RarityUncommonThreshold >= request.RarityRareThreshold ||
            request.RarityRareThreshold >= request.RarityEpicThreshold ||
            request.RarityEpicThreshold >= request.RarityLegendaryThreshold ||
            request.RarityLegendaryThreshold >= request.RarityMythicalThreshold)
        {
            return Problem(
                title: "Invalid rarity thresholds",
                detail: "Rarity thresholds must be at least 1 and strictly increasing (Uncommon < Rare < Epic < Legendary < Mythical).",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!double.IsFinite(request.BoostModeRarityMultiplier) ||
            !double.IsFinite(request.LineSnapChance) ||
            !double.IsFinite(request.RodSnapChance) ||
            !double.IsFinite(request.ReelJamChance) ||
            !double.IsFinite(request.TackleBoxLostChance) ||
            !double.IsFinite(request.NetBreakChance) ||
            !double.IsFinite(request.RepairCostMultiplier))
        {
            return Problem(title: "Invalid settings", detail: "Numeric settings must be finite numbers.", statusCode: StatusCodes.Status400BadRequest);
        }

        FishingSettings current;
        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            current = await fishingService.GetSettings() ?? new FishingSettings();
            current.Enabled = request.Enabled;
            current.OnlineOnly = request.OnlineOnly;
            current.BoostMode = request.BoostMode;
            current.BoostModeRarityMultiplier = Math.Clamp(request.BoostModeRarityMultiplier, 1.0, 10.0);
            current.NormalCooldownSeconds = Math.Clamp(request.NormalCooldownSeconds, 0, 3600);
            current.TournamentCooldownSeconds = Math.Clamp(request.TournamentCooldownSeconds, 0, 3600);
            current.AnnounceCooldownInChat = request.AnnounceCooldownInChat;
            current.AnnounceTournamentLeadChanges = request.AnnounceTournamentLeadChanges;
            current.AnnounceTournamentCountdown = request.AnnounceTournamentCountdown;
            current.LineSnapChance = Math.Clamp(request.LineSnapChance, 0.0, 1.0);
            current.RodSnapChance = Math.Clamp(request.RodSnapChance, 0.0, 1.0);
            current.ReelJamChance = Math.Clamp(request.ReelJamChance, 0.0, 1.0);
            current.TackleBoxLostChance = Math.Clamp(request.TackleBoxLostChance, 0.0, 1.0);
            current.NetBreakChance = Math.Clamp(request.NetBreakChance, 0.0, 1.0);
            current.RepairCostMultiplier = Math.Clamp(request.RepairCostMultiplier, 0.0, 10.0);
            current.RarityUncommonThreshold = request.RarityUncommonThreshold;
            current.RarityRareThreshold = request.RarityRareThreshold;
            current.RarityEpicThreshold = request.RarityEpicThreshold;
            current.RarityLegendaryThreshold = request.RarityLegendaryThreshold;
            current.RarityMythicalThreshold = request.RarityMythicalThreshold;

            await fishingService.UpdateSettings(current);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        helpDataService.InvalidateCache();
        return Ok(current);
    }

    [HttpPut("overlay")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> SaveOverlaySettings(
        [FromBody] SaveFishingOverlayRequest? request,
        CancellationToken cancellationToken)
    {
        if (request?.OverlayDisplay == null)
        {
            return Problem(title: "Invalid overlay settings", detail: "Overlay display payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!double.IsFinite(request.SoundVolume))
        {
            return Problem(title: "Invalid sound volume", detail: "Sound volume must be a finite number.", statusCode: StatusCodes.Status400BadRequest);
        }

        FishingSettings currentSettings;
        FishingOverlayDisplaySettings nextDisplay;
        var settingsCommitted = false;
        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            currentSettings = await fishingService.GetSettings() ?? new FishingSettings();
            var existingDisplay = await overlayDisplaySettingsService.GetAsync();

            nextDisplay = request.OverlayDisplay;
            nextDisplay.CustomFishSoundVolumesDb = new Dictionary<string, double>(
                existingDisplay.CustomFishSoundVolumesDb,
                StringComparer.OrdinalIgnoreCase);
            nextDisplay.Normalize();

            currentSettings.DisplayDurationMs = Math.Clamp(request.DisplayDurationMs, 1000, 30000);
            currentSettings.EnableCastAnimation = request.EnableCastAnimation;
            currentSettings.CastAnimationMs = Math.Clamp(request.CastAnimationMs, 500, 5000);
            currentSettings.SoundEnabled = request.SoundEnabled;
            currentSettings.SoundVolume = Math.Clamp(request.SoundVolume, 0.0, 1.0);

            currentSettings.CastSoundPath = nextDisplay.CastSound?.AudioFile;
            currentSettings.BiteSoundPath = nextDisplay.BiteSound?.AudioFile;
            currentSettings.CatchCommonSoundPath = nextDisplay.CatchCommonSound?.AudioFile;
            currentSettings.CatchRareSoundPath = nextDisplay.CatchRareSound?.AudioFile;
            currentSettings.CatchLegendarySoundPath = nextDisplay.CatchLegendarySound?.AudioFile;
            currentSettings.AccidentSoundPath = nextDisplay.AccidentSound?.AudioFile;
            currentSettings.FrenzySoundPath = nextDisplay.FrenzySound?.AudioFile;

            await fishingService.UpdateSettings(currentSettings);
            settingsCommitted = true;
            await overlayDisplaySettingsService.SaveAsync(nextDisplay);
        }
        catch (Exception ex) when (settingsCommitted)
        {
            logger.LogError(ex, "Fishing overlay core settings saved, but the overlay display document failed to save.");
            audioResolver.InvalidateCache();
            helpDataService.InvalidateCache();
            return Problem(
                title: "Overlay settings partially saved",
                detail: "Display duration, cast animation, and sound settings were saved, but the overlay display layout (banner modes, per-sound settings) failed to save. Refresh and try again.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        audioResolver.InvalidateCache();
        helpDataService.InvalidateCache();
        return Ok(new { settings = currentSettings, overlayDisplay = nextDisplay });
    }

    [HttpPost("overlay/test-catch")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> TestCatchOnOverlay([FromBody] TestCatchRequest? request)
    {
        if (request == null || !Enum.IsDefined(typeof(FishRarity), request.Rarity))
        {
            return Problem(title: "Invalid test catch", detail: "Valid fish rarity is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var rarity = (FishRarity)request.Rarity;
        var currentSettings = await fishingService.GetSettings() ?? new FishingSettings();
        await overlayDisplaySettingsService.GetAsync();

        var audio = request.SuppressCustomSound
            ? audioResolver.ResolveForCatch(currentSettings, rarity, null)
            : (audioResolver is FishingAudioResolver concreteResolver
                ? concreteResolver.ResolveForCatch(currentSettings, rarity, request.ImageFileName, request.Name)
                : audioResolver.ResolveForCatch(currentSettings, rarity, request.ImageFileName));

        var catchVol = audio.CatchSoundVolume ?? audio.SoundVolume;
        if (request.OverrideCustomVolumeDb.HasValue &&
            double.IsFinite(request.OverrideCustomVolumeDb.Value) &&
            !string.IsNullOrWhiteSpace(audio.CatchSoundUrl) &&
            audio.CatchSoundUrl.StartsWith("/fishes/", StringComparison.OrdinalIgnoreCase))
        {
            catchVol = AudioDecibels.DbToGain(Math.Clamp(request.OverrideCustomVolumeDb.Value, -100.0, 0.0));
        }

        var payload = new
        {
            fishing = new
            {
                username = "TestAngler",
                fishName = string.IsNullOrWhiteSpace(request.Name) ? "Test Fish" : request.Name.Trim(),
                rarity = rarity.ToString(),
                stars = 2,
                weight = request.BaseWeight > 0 ? request.BaseWeight : 1.5,
                gold = request.BaseGold > 0 ? request.BaseGold : 25,
                imageFileName = request.ImageFileName ?? string.Empty,
                enableCastAnimation = currentSettings.EnableCastAnimation,
                castAnimationMs = currentSettings.CastAnimationMs,
                soundEnabled = audio.SoundEnabled,
                soundVolume = audio.SoundVolume,
                castSoundUrl = audio.CastSoundUrl,
                castSoundVolume = audio.CastSoundVolume ?? audio.SoundVolume,
                biteSoundUrl = audio.BiteSoundUrl,
                biteSoundVolume = audio.BiteSoundVolume ?? audio.SoundVolume,
                catchSoundUrl = audio.CatchSoundUrl,
                catchSoundVolume = catchVol,
                accidentSoundUrl = audio.AccidentSoundUrl,
                accidentSoundVolume = audio.AccidentSoundVolume ?? audio.SoundVolume,
                duration = currentSettings.DisplayDurationMs
            }
        };

        if (!await webSocketMessenger.TryAddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(payload)))
        {
            return PreviewNotQueued();
        }
        return NoContent();
    }

    [HttpPost("overlay/test-preset/{preset}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> TestOverlayPreset(string preset)
    {
        var currentSettings = await fishingService.GetSettings() ?? new FishingSettings();
        await overlayDisplaySettingsService.GetAsync();
        var allFish = await fishingService.GetAllFishTypes();
        var sampleFish = allFish.FirstOrDefault(f => f.Enabled && !string.IsNullOrEmpty(f.ImageFileName)) ?? allFish.FirstOrDefault();

        switch (preset.Trim().ToLowerInvariant())
        {
            case "common":
            {
                var audio = audioResolver.ResolveForCatch(currentSettings, FishRarity.Common, sampleFish?.ImageFileName);
                var queued = await QueueOverlayCatchAsync(currentSettings, audio, new
                {
                    username = "TestAngler",
                    fishName = sampleFish?.Name ?? "Bluegill",
                    rarity = FishRarity.Common.ToString(),
                    stars = 1,
                    weight = sampleFish?.BaseWeight ?? 1.2,
                    gold = sampleFish?.BaseGold ?? 15,
                    imageFileName = sampleFish?.ImageFileName ?? string.Empty,
                });
                return queued ? NoContent() : PreviewNotQueued();
            }
            case "legendary":
            {
                var legFish = allFish.FirstOrDefault(f => f.Rarity >= FishRarity.Legendary) ?? sampleFish;
                var audio = audioResolver.ResolveForCatch(currentSettings, FishRarity.Legendary, legFish?.ImageFileName);
                var queued = await QueueOverlayCatchAsync(currentSettings, audio, new
                {
                    username = "TestAngler",
                    fishName = legFish?.Name ?? "Golden Leviathan",
                    rarity = FishRarity.Legendary.ToString(),
                    stars = 3,
                    weight = Math.Round((legFish?.BaseWeight ?? 12.0) * 1.15, 2),
                    gold = Math.Max(250, legFish?.BaseGold ?? 250),
                    imageFileName = legFish?.ImageFileName ?? string.Empty,
                    isNewSpecies = true,
                    isPersonalBest = true,
                    isFrenzyBonus = true,
                    triggeredBoosts = new[] { "Master Rod (+20% Rarity)", "Golden Lure (+15% Stars)" },
                    tournamentMatches = new[] { "Quick Blitz: 1st Place!" },
                    pointRewards = new[] { "+500 Channel Points" },
                });
                return queued ? NoContent() : PreviewNotQueued();
            }
            case "multicast":
            {
                var picks = allFish.Where(f => f.Enabled).Take(3).ToList();
                var queuedCount = 0;
                for (var i = 0; i < 3; i++)
                {
                    var pick = i < picks.Count ? picks[i] : sampleFish;
                    var rarity = pick?.Rarity ?? (i == 2 ? FishRarity.Rare : FishRarity.Common);
                    var audio = audioResolver.ResolveForCatch(currentSettings, rarity, pick?.ImageFileName);
                    if (await QueueOverlayCatchAsync(currentSettings, audio, new
                    {
                        username = "TestAngler",
                        fishName = pick?.Name ?? $"Combo Fish #{i + 1}",
                        rarity = rarity.ToString(),
                        stars = Math.Min(3, i + 1),
                        weight = pick?.BaseWeight ?? (1.5 + i),
                        gold = pick?.BaseGold ?? (20 + i * 15),
                        imageFileName = pick?.ImageFileName ?? string.Empty,
                        batchIndex = i + 1,
                        batchTotal = 3,
                    }))
                    {
                        queuedCount++;
                    }
                }
                return queuedCount == 3 ? NoContent() : PreviewNotQueued();
            }
            case "rodsnap":
            {
                var audio = audioResolver.ResolveForCatch(currentSettings, FishRarity.Common, null);
                var payload = new
                {
                    fishing = new
                    {
                        username = "TestAngler",
                        isAccident = true,
                        rodSnapped = true,
                        accidentReason = "Your rod snapped under the weight of a monster fish!",
                        lostItems = new[] { "Carbon Fiber Rod", "Braided Line" },
                        totalGoldLost = 125,
                        enableCastAnimation = currentSettings.EnableCastAnimation,
                        castAnimationMs = currentSettings.CastAnimationMs,
                        soundEnabled = audio.SoundEnabled,
                        soundVolume = audio.SoundVolume,
                        castSoundUrl = audio.CastSoundUrl,
                        castSoundVolume = audio.CastSoundVolume ?? audio.SoundVolume,
                        biteSoundUrl = audio.BiteSoundUrl,
                        biteSoundVolume = audio.BiteSoundVolume ?? audio.SoundVolume,
                        catchSoundUrl = audio.CatchSoundUrl,
                        catchSoundVolume = audio.CatchSoundVolume ?? audio.SoundVolume,
                        accidentSoundUrl = audio.AccidentSoundUrl,
                        accidentSoundVolume = audio.AccidentSoundVolume ?? audio.SoundVolume,
                        duration = currentSettings.DisplayDurationMs
                    }
                };
                return await webSocketMessenger.TryAddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(payload))
                    ? NoContent()
                    : PreviewNotQueued();
            }
            default:
                return Problem(title: "Unknown preset", detail: $"Unknown overlay test preset '{preset}'.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("frenzy/start")]
    [ProducesResponseType(typeof(FishingFrenzyStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingFrenzyStateDto>> StartFrenzy([FromBody] StartFrenzyRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Invalid frenzy", detail: "Frenzy name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!double.IsFinite(request.RarityMultiplier))
        {
            return Problem(title: "Invalid multiplier", detail: "Rarity multiplier must be a finite number.", statusCode: StatusCodes.Status400BadRequest);
        }

        var duration = Math.Clamp(request.DurationMinutes, 1, 180);
        var mult = Math.Clamp(request.RarityMultiplier, 1.0, 10.0);
        var category = string.IsNullOrWhiteSpace(request.TargetCategory) ? null : request.TargetCategory.Trim();
        var state = await frenzyService.StartFrenzyAsync(
            request.Name.Trim(),
            duration,
            mult,
            category,
            category == null ? 0.0 : 0.5,
            announceInChat: true);

        return Ok(MapFrenzyDto(state));
    }

    [HttpPost("frenzy/stop")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> StopFrenzy()
    {
        var stopped = await frenzyService.StopFrenzyAsync(announceInChat: true);
        if (!stopped)
        {
            return Problem(title: "No active frenzy", detail: "No fishing frenzy is currently active.", statusCode: StatusCodes.Status409Conflict);
        }
        return NoContent();
    }

    [HttpPut("catch-rewards")]
    [ProducesResponseType(typeof(List<FishingCatchRewardRule>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FishingCatchRewardRule>>> SaveCatchRewards(
        [FromBody] SaveCatchRewardsRequest? request,
        CancellationToken cancellationToken)
    {
        if (request?.Rules == null || request.Rules.Any(r => r == null))
        {
            return Problem(title: "Invalid catch rewards", detail: "Rules list cannot be null or contain null entries.", statusCode: StatusCodes.Status400BadRequest);
        }

        foreach (var rule in request.Rules)
        {
            if (rule.PointTypeId == Guid.Empty)
            {
                return Problem(title: "Invalid catch reward rule", detail: "Each catch reward rule must select a point type.", statusCode: StatusCodes.Status400BadRequest);
            }
            if (rule.FlatAmount < 0 || rule.BaseMultiplier < 0 || rule.NewDexBonusPercent < 0 || rule.PersonalBestBonusPercent < 0)
            {
                return Problem(title: "Invalid catch reward rule", detail: "Reward amounts and multipliers cannot be negative.", statusCode: StatusCodes.Status400BadRequest);
            }
            if ((rule.MinRarity.HasValue && !Enum.IsDefined(rule.MinRarity.Value)) ||
                (rule.MaxRarity.HasValue && !Enum.IsDefined(rule.MaxRarity.Value)))
            {
                return Problem(title: "Invalid catch reward rule", detail: "Unknown rarity bound.", statusCode: StatusCodes.Status400BadRequest);
            }
            if (rule.MinRarity.HasValue && rule.MaxRarity.HasValue && rule.MinRarity.Value > rule.MaxRarity.Value)
            {
                return Problem(title: "Invalid catch reward rule", detail: "Minimum rarity cannot be higher than maximum rarity.", statusCode: StatusCodes.Status400BadRequest);
            }
        }

        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            var current = await fishingService.GetSettings() ?? new FishingSettings();
            current.CatchRewardsJson = FishingCatchRewardCalculator.SerializeRules(request.Rules);
            await fishingService.UpdateSettings(current);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        return Ok(request.Rules);
    }

    [HttpPut("messages")]
    [ProducesResponseType(typeof(FishingMessageSettings), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingMessageSettings>> SaveMessages([FromBody] FishingMessageSettings? request)
    {
        if (request == null)
        {
            return Problem(title: "Invalid messages", detail: "Messages payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        await messageSettingsService.SaveAsync(request);
        return Ok(request);
    }

    [HttpPost("reset-user-data")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetAllUserData()
    {
        await fishingService.ResetAllUserData();
        return NoContent();
    }

    // =========================================================================
    // TOURNAMENTS
    // =========================================================================

    [HttpGet("tournaments")]
    [ProducesResponseType(typeof(List<FishingTournamentAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FishingTournamentAdminDto>>> GetTournaments()
    {
        var fishTypes = await fishingService.GetAllFishTypes();
        var tournaments = await fishingService.GetAllFishingTournaments(100);
        return Ok(tournaments.Select(t => MapTournamentDto(t, fishTypes)).ToList());
    }

    [HttpPut("tournaments/quick-template")]
    [ProducesResponseType(typeof(List<QuickTournamentRewardEntry>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<QuickTournamentRewardEntry>>> SaveQuickTournamentTemplate(
        [FromBody] SaveQuickTournamentTemplateRequest? request,
        CancellationToken cancellationToken)
    {
        if (request?.Entries == null)
        {
            return Problem(title: "Invalid template", detail: "Entries cannot be null.", statusCode: StatusCodes.Status400BadRequest);
        }

        var templateError = ValidateQuickRewardEntries(request.Entries);
        if (templateError != null)
        {
            return Problem(title: "Invalid template entry", detail: templateError, statusCode: StatusCodes.Status400BadRequest);
        }

        await SettingsWriteLock.WaitAsync(cancellationToken);
        try
        {
            var current = await fishingService.GetSettings() ?? new FishingSettings();
            current.QuickTournamentRewardsJson = FishingCatchRewardCalculator.SerializeQuickTournamentRewards(request.Entries);
            await fishingService.UpdateSettings(current);
        }
        finally
        {
            SettingsWriteLock.Release();
        }

        return Ok(request.Entries);
    }

    [HttpPost("tournaments/quick")]
    [ProducesResponseType(typeof(QuickTournamentLaunchResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuickTournamentLaunchResultDto>> LaunchQuickTournament([FromBody] LaunchQuickTournamentApiRequest? request)
    {
        if (request == null)
        {
            return Problem(title: "Invalid request", detail: "Quick tournament payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.RewardOverrides != null)
        {
            var overrideError = ValidateQuickRewardEntries(request.RewardOverrides);
            if (overrideError != null)
            {
                return Problem(title: "Invalid payout override", detail: overrideError, statusCode: StatusCodes.Status400BadRequest);
            }
        }

        FishingTournamentScoreCategory? scoreOverride = null;
        if (request.ScoreCategoryOverride.HasValue)
        {
            if (!Enum.IsDefined(typeof(FishingTournamentScoreCategory), request.ScoreCategoryOverride.Value))
            {
                return Problem(title: "Invalid score category", detail: "Unknown score category.", statusCode: StatusCodes.Status400BadRequest);
            }
            scoreOverride = (FishingTournamentScoreCategory)request.ScoreCategoryOverride.Value;
        }

        var duration = Math.Clamp(request.DurationMinutes, 1, 240);
        var req = new QuickTournamentRequest(
            string.IsNullOrWhiteSpace(request.Theme) ? "Random" : request.Theme.Trim(),
            duration,
            string.IsNullOrWhiteSpace(request.CustomName) ? null : request.CustomName.Trim(),
            request.RewardOverrides,
            scoreOverride,
            request.ThemeIsCategory && !string.IsNullOrWhiteSpace(request.Theme));

        var tournament = await fishingService.StartQuickTournamentAsync(req);

        string? warning = null;
        var frenzyActivated = false;
        var frenzyNote = string.Empty;
        if (request.PairWithFrenzy)
        {
            try
            {
                var mult = double.IsFinite(request.FrenzyMultiplier) ? Math.Clamp(request.FrenzyMultiplier, 1.1, 10.0) : 1.75;
                var targetCat = tournament.EligibleCategories?.FirstOrDefault()?.Category;
                var frenzyState = await frenzyService.StartFrenzyAsync(
                    $"{tournament.Name} Frenzy",
                    tournament.RunDurationMinutes > 0 ? tournament.RunDurationMinutes : duration,
                    mult,
                    targetCat,
                    string.IsNullOrWhiteSpace(targetCat) ? 0.0 : 0.45,
                    announceInChat: false,
                    linkedTournamentId: tournament.Id);
                frenzyActivated = frenzyState.IsActiveAt(DateTime.UtcNow);
                if (frenzyActivated)
                {
                    frenzyNote = $" Paired with {mult:0.##}x Frenzy!";
                }
                else
                {
                    warning = "Tournament launched, but the paired Frenzy was skipped because the tournament had already ended.";
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Quick tournament {TournamentId} launched, but the paired Frenzy failed to start.", tournament.Id);
                warning = "Tournament launched, but the paired Frenzy failed to start.";
            }
        }

        try
        {
            var msgs = await messageSettingsService.GetAsync();
            var formatted = FishingMessageSettings.Format(
                msgs.QuickTournamentStart,
                ("name", tournament.Name),
                ("minutes", (tournament.RunDurationMinutes > 0 ? tournament.RunDurationMinutes : duration).ToString()),
                ("category", FishingFormatHelper.FormatScoreCategory(tournament.PrimaryScoreCategory)),
                ("frenzyNote", frenzyNote));
            if (!string.IsNullOrWhiteSpace(formatted))
            {
                await serviceBackbone.SendChatMessage(formatted);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Quick tournament launched, but sending chat announcement failed.");
            warning ??= "Tournament launched, but the chat announcement failed to send.";
        }

        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(new QuickTournamentLaunchResultDto(MapTournamentDto(tournament, fishTypes), frenzyActivated, warning));
    }

    [HttpPost("tournaments/{id:guid}/clone-start")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> CloneAndStartTournament(Guid id, [FromBody] CloneStartTournamentRequest? request)
    {
        var dur = request?.DurationOverrideMinutes.HasValue == true
            ? Math.Clamp(request.DurationOverrideMinutes.Value, 1, 240)
            : (int?)null;
        var started = await fishingService.CloneAndStartFishingTournament(id, dur);
        if (started == null)
        {
            return Problem(title: "Not found", detail: "Source tournament not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(started, fishTypes));
    }

    [HttpPost("tournaments/{id:guid}/duplicate")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> DuplicateTournament(Guid id)
    {
        var source = await fishingService.GetFishingTournamentById(id);
        if (source == null)
        {
            return Problem(title: "Not found", detail: "Source tournament not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var newId = Guid.NewGuid();
        var copy = new FishingTournament
        {
            Id = newId,
            Name = $"{source.Name} (Copy)",
            Description = source.Description,
            Status = FishingTournamentStatus.Draft,
            PrimaryScoreCategory = source.PrimaryScoreCategory,
            RunDurationMinutes = Math.Max(1, source.RunDurationMinutes),
            Enabled = source.Enabled,
            EntryFeeAmount = source.EntryFeeAmount,
            EntryFeePointTypeId = source.EntryFeePointTypeId,
            EligibleFish = (source.EligibleFish ?? [])
                .Select(f => new FishingTournamentFishType { Id = Guid.NewGuid(), FishingTournamentId = newId, FishTypeId = f.FishTypeId })
                .ToList(),
            EligibleCategories = (source.EligibleCategories ?? [])
                .Select(c => new FishingTournamentEligibleCategory { Id = Guid.NewGuid(), FishingTournamentId = newId, Category = c.Category })
                .ToList(),
            RewardRules = (source.RewardRules ?? [])
                .Select(r => new FishingTournamentRewardRule
                {
                    Id = Guid.NewGuid(),
                    FishingTournamentId = newId,
                    ScoreCategory = r.ScoreCategory,
                    TargetFishTypeId = r.TargetFishTypeId,
                    Placement = r.Placement,
                    RewardKind = r.RewardKind,
                    Points = r.Points,
                    EntryFeePercentage = r.EntryFeePercentage,
                    PointTypeId = r.PointTypeId,
                    GoldAmount = r.GoldAmount,
                    Enabled = r.Enabled
                }).ToList()
        };

        var saved = await fishingService.SaveFishingTournament(copy);
        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(saved, fishTypes));
    }

    [HttpPost("tournaments/{id:guid}/start")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> StartTournament(Guid id)
    {
        var started = await fishingService.StartFishingTournament(id);
        if (started == null)
        {
            return Problem(title: "Not found", detail: "Tournament not found.", statusCode: StatusCodes.Status404NotFound);
        }
        if (started.Status != FishingTournamentStatus.Active)
        {
            return Problem(
                title: "Tournament not started",
                detail: $"This tournament is {started.Status} and cannot be started. Reopen it first.",
                statusCode: StatusCodes.Status409Conflict);
        }
        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(started, fishTypes));
    }

    [HttpPost("tournaments/{id:guid}/end")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> EndTournament(Guid id)
    {
        var ended = await fishingService.EndFishingTournament(id);
        if (ended == null)
        {
            return Problem(title: "Not found", detail: "Tournament not found or already ended.", statusCode: StatusCodes.Status404NotFound);
        }
        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(ended, fishTypes));
    }

    [HttpPost("tournaments/{id:guid}/reopen")]
    [ProducesResponseType(typeof(FishingTournamentAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingTournamentAdminDto>> ReopenTournament(Guid id)
    {
        var reopened = await fishingService.ReopenFishingTournament(id);
        if (reopened == null)
        {
            return Problem(title: "Not found", detail: "Tournament not found or could not be reopened.", statusCode: StatusCodes.Status404NotFound);
        }
        var fishTypes = await fishingService.GetAllFishTypes();
        return Ok(MapTournamentDto(reopened, fishTypes));
    }

    [HttpDelete("tournaments/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTournament(Guid id)
    {
        await fishingService.DeleteFishingTournament(id);
        return NoContent();
    }

    [HttpPost("tournaments/clean-orphaned")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> CleanOrphanedCategories()
    {
        var removedCount = await fishingService.CleanOrphanedTournamentCategories();
        return Ok(new { removedCount });
    }

    // =========================================================================
    // SIMULATOR & PLAYER MANAGEMENT
    // =========================================================================

    [HttpPost("simulate")]
    [ProducesResponseType(typeof(FishingSimulationResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingSimulationResultDto>> Simulate([FromBody] RunFishingSimulationRequest? request)
    {
        var iterations = Math.Clamp(request?.Iterations ?? 100, 1, 10000);
        var itemIds = (request?.ShopItemIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var sim = await analyticsService.SimulateFishing(iterations, itemIds);

        var rarityCounts = (sim.RarityCounts ?? [])
            .OrderBy(kv => (int)kv.Key)
            .Select(kv => new FishingSimulationCountItemDto(kv.Key.ToString(), kv.Value))
            .ToList();
        var starCounts = (sim.StarCounts ?? [])
            .OrderByDescending(kv => kv.Key)
            .Select(kv => new FishingSimulationCountItemDto(kv.Key.ToString(), kv.Value))
            .ToList();
        var topFish = (sim.FishCounts ?? [])
            .OrderByDescending(kv => kv.Value)
            .Take(10)
            .Select(kv => new FishingSimulationCountItemDto(kv.Key, kv.Value))
            .ToList();

        return Ok(new FishingSimulationResultDto(
            sim.TotalIterations,
            sim.SuccessfulCatches,
            sim.FailedAttempts,
            sim.LineSnapCount,
            sim.RodSnapCount,
            sim.SnapFailureRatePercent,
            sim.AppliedLineSnapChance,
            sim.AppliedRodSnapChance,
            sim.TotalGold,
            sim.SnapReplacementCostTotal,
            sim.NetGoldAfterSnapCosts,
            sim.AverageGold,
            sim.NetAverageGoldPerAttempt,
            sim.AverageWeight,
            sim.MinWeight,
            sim.MaxWeight,
            sim.HeaviestFish ?? string.Empty,
            sim.BoostModeUsed,
            sim.BoostModeMultiplier,
            sim.ItemsUsed ?? [],
            rarityCounts,
            starCounts,
            topFish));
    }

    [HttpPost("players/gold")]
    [ProducesResponseType(typeof(FishingPlayerGoldDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingPlayerGoldDto>> ManagePlayerGold([FromBody] ManagePlayerGoldRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Action))
        {
            return Problem(title: "Invalid gold request", detail: "UserId and action are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var userId = request.UserId.Trim();
        var username = string.IsNullOrWhiteSpace(request.Username) ? userId : request.Username.Trim();
        switch (request.Action.Trim().ToLowerInvariant())
        {
            case "add":
                if (request.Amount <= 0)
                    return Problem(title: "Invalid amount", detail: "Amount to add must be greater than 0.", statusCode: StatusCodes.Status400BadRequest);
                if (!await fishingService.AddGoldToUser(userId, username, request.Amount))
                    return Problem(title: "Balance limit exceeded", detail: $"Adding this amount would exceed the maximum gold balance of {int.MaxValue:N0}g.", statusCode: StatusCodes.Status400BadRequest);
                break;
            case "remove":
                if (request.Amount <= 0)
                    return Problem(title: "Invalid amount", detail: "Amount to remove must be greater than 0.", statusCode: StatusCodes.Status400BadRequest);
                if (!await fishingService.RemoveGoldFromUser(userId, request.Amount))
                    return Problem(title: "Insufficient gold", detail: "The player does not have enough gold to remove that amount.", statusCode: StatusCodes.Status409Conflict);
                break;
            case "set":
                if (request.Amount < 0)
                    return Problem(title: "Invalid amount", detail: "Gold balance cannot be negative.", statusCode: StatusCodes.Status400BadRequest);
                await fishingService.SetUserGold(userId, username, request.Amount);
                break;
            default:
                return Problem(title: "Invalid action", detail: $"Unknown gold action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
        }

        var updated = await fishingService.GetUserGold(userId);
        return Ok(new FishingPlayerGoldDto(userId, updated?.Username ?? username, updated?.TotalGold ?? 0));
    }

    [HttpPost("players/give-item")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GivePlayerItem([FromBody] GivePlayerItemRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.UserId) || request.ShopItemId == Guid.Empty)
        {
            return Problem(title: "Invalid give-item request", detail: "UserId and ShopItemId are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var item = await shopService.GetShopItemById(request.ShopItemId);
        if (item == null)
        {
            return Problem(title: "Not found", detail: "Shop item not found.", statusCode: StatusCodes.Status404NotFound);
        }

        await inventoryService.GiveItemToUser(request.UserId.Trim(), request.ShopItemId);
        return NoContent();
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private async Task<FishingAdminStateDto> BuildStateAsync()
    {
        var activeCmdName = "fish";
        try
        {
            var dbFishCmd = await commandHandler.GetDefaultCommandByDefaultCommandName("fish");
            if (!string.IsNullOrWhiteSpace(dbFishCmd?.CustomCommandName))
            {
                activeCmdName = dbFishCmd.CustomCommandName.TrimStart('!');
            }
            else
            {
                var fallback = commandHandler.GetCommand("fish");
                if (!string.IsNullOrWhiteSpace(fallback?.CommandProperties?.CommandName))
                {
                    activeCmdName = fallback.CommandProperties.CommandName.TrimStart('!');
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not resolve active fish command name.");
        }

        var hasConflict = false;
        try
        {
            var conflicting = await actionCommandService.GetByCommandNameAsync(activeCmdName);
            hasConflict = conflicting is { Disabled: false };
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not check conflicting fish action command.");
        }

        var overlayKey = string.Empty;
        try
        {
            overlayKey = await overlaySecurityService.GetOverlayKeyAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load overlay key for Fishing Admin.");
        }

        var settings = await fishingService.GetSettings() ?? new FishingSettings();
        settings.LineSnapChance = Math.Clamp(settings.LineSnapChance, 0.0, 1.0);
        settings.RodSnapChance = Math.Clamp(settings.RodSnapChance, 0.0, 1.0);
        settings.ReelJamChance = Math.Clamp(settings.ReelJamChance, 0.0, 1.0);
        settings.TackleBoxLostChance = Math.Clamp(settings.TackleBoxLostChance, 0.0, 1.0);
        settings.NetBreakChance = Math.Clamp(settings.NetBreakChance, 0.0, 1.0);
        settings.RepairCostMultiplier = Math.Max(0.0, settings.RepairCostMultiplier);

        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        overlayDisplay.EnsureSoundConfigsInitialized(settings);

        var fishTypes = await fishingService.GetAllFishTypes();
        var shopItems = await shopService.GetAllShopItems();
        var players = await fishingService.GetAllPlayersWithGold();
        var tournaments = await fishingService.GetAllFishingTournaments(100);
        var messages = await messageSettingsService.GetAsync();
        var activeFrenzy = frenzyService.GetActiveFrenzy();
        var pointTypes = (await pointsSystem.GetPointTypes())
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new FishingOptionDto(p.Id.ToString(), p.Name))
            .ToList();

        return new FishingAdminStateDto(
            activeCmdName,
            hasConflict,
            overlayKey,
            fishTypes.Select(f => MapFishDto(f, overlayDisplay)).ToList(),
            shopItems.Select(MapShopItemDto).ToList(),
            players.Select(p => new FishingPlayerGoldDto(p.UserId, p.Username, p.TotalGold)).ToList(),
            settings,
            FishingCatchRewardCalculator.ParseRules(settings.CatchRewardsJson),
            FishingCatchRewardCalculator.ParseQuickTournamentRewards(settings.QuickTournamentRewardsJson),
            overlayDisplay,
            messages,
            new FishingMessageSettings(),
            activeFrenzy == null ? null : MapFrenzyDto(activeFrenzy),
            tournaments.Select(t => MapTournamentDto(t, fishTypes)).ToList(),
            pointTypes);
    }

    private FishTypeAdminDto MapFishDto(FishType fish, FishingOverlayDisplaySettings overlayDisplay)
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
            (fish.Categories ?? []).Select(c => c.Category).Where(c => !string.IsNullOrWhiteSpace(c)).ToList());
    }

    private static FishingShopItemAdminDto MapShopItemDto(FishingShopItem item) => new(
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

    private static FishingFrenzyStateDto MapFrenzyDto(FishingFrenzyState f) => new(
        f.Name,
        f.RarityMultiplier,
        f.TargetCategory,
        f.CategoryBoost,
        f.StartedAtUtc,
        f.EndsAtUtc,
        f.LinkedTournamentId);

    private static FishingTournamentAdminDto MapTournamentDto(FishingTournament t, List<FishType> allFish)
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

    private static string? ValidateFishRequest(SaveFishTypeRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Name))
            return "Fish name is required.";
        if (!Enum.IsDefined(typeof(FishRarity), request.Rarity))
            return "Invalid fish rarity.";
        if (!double.IsFinite(request.BaseWeight) || request.BaseWeight < 0)
            return "Base weight must be a non-negative finite number.";
        if (request.BaseGold < 1)
            return "Base gold must be at least 1.";
        return null;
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

    private async Task UpdateCustomFishSoundVolumeSafeAsync(FishType fish, double? volumeDb)
    {
        if (!volumeDb.HasValue || !double.IsFinite(volumeDb.Value)) return;
        var soundKey = GetFishSoundKey(fish);
        if (string.IsNullOrWhiteSpace(soundKey)) return;
        await SettingsWriteLock.WaitAsync();
        try
        {
            var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
            overlayDisplay.CustomFishSoundVolumesDb[soundKey] = Math.Clamp(volumeDb.Value, -100.0, 0.0);
            await overlayDisplaySettingsService.SaveAsync(overlayDisplay);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Saving custom sound volume for fish {FishId} failed.", fish.Id);
        }
        finally
        {
            SettingsWriteLock.Release();
        }
        audioResolver.InvalidateCache();
    }

    private ObjectResult PreviewNotQueued() => Problem(
        title: "Preview not sent",
        detail: "The preview was not queued: no fishing overlay is connected, or the overlay messenger is paused or full.",
        statusCode: StatusCodes.Status409Conflict);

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

    internal static string? ValidateQuickRewardEntries(List<QuickTournamentRewardEntry> entries)
    {
        if (entries.Any(e => e == null))
            return "Payout rows cannot be null.";
        if (entries.Any(e => e.PointTypeId == Guid.Empty || e.Placement < 1 || e.Placement > 10 || e.Points < 0 || (e.GoldAmount.HasValue && e.GoldAmount.Value < 0)))
            return "Each payout row must specify a valid placement (1-10), point type, and non-negative amounts.";
        var duplicate = entries.GroupBy(e => (e.Placement, e.PointTypeId)).FirstOrDefault(g => g.Count() > 1);
        if (duplicate != null)
            return $"Placement #{duplicate.Key.Placement} has more than one row for the same point type. Combine them into one row.";
        return null;
    }

    private async Task<HashSet<string>> GetOtherFishMediaKeysAsync(Guid fishId)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var other in await fishingService.GetAllFishTypes())
        {
            if (other.Id == fishId) continue;
            var key = GetFishSoundKey(other);
            if (!string.IsNullOrWhiteSpace(key)) keys.Add(key);
            var nameKey = SanitizeFileName(other.Name);
            if (!string.IsNullOrWhiteSpace(nameKey)) keys.Add(nameKey);
        }
        return keys;
    }

    private static string BuildUniqueMediaKey(FishType fish, HashSet<string> otherFishKeys)
    {
        var baseKey = SanitizeFileName(fish.Name);
        if (string.IsNullOrWhiteSpace(baseKey))
        {
            return fish.Id.ToString("N");
        }
        return otherFishKeys.Contains(baseKey) ? $"{baseKey}_{fish.Id.ToString("N")[..8]}" : baseKey;
    }

    private void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not remove staging directory {Path}.", path);
        }
    }

    private async Task<bool> QueueOverlayCatchAsync(FishingSettings settings, ResolvedFishingAudioUrls audio, object catchFields)
    {
        var dict = JsonSerializer.Deserialize<Dictionary<string, object?>>(JsonSerializer.Serialize(catchFields)) ?? [];
        dict["enableCastAnimation"] = settings.EnableCastAnimation;
        dict["castAnimationMs"] = settings.CastAnimationMs;
        dict["soundEnabled"] = audio.SoundEnabled;
        dict["soundVolume"] = audio.SoundVolume;
        dict["castSoundUrl"] = audio.CastSoundUrl;
        dict["castSoundVolume"] = audio.CastSoundVolume ?? audio.SoundVolume;
        dict["biteSoundUrl"] = audio.BiteSoundUrl;
        dict["biteSoundVolume"] = audio.BiteSoundVolume ?? audio.SoundVolume;
        dict["catchSoundUrl"] = audio.CatchSoundUrl;
        dict["catchSoundVolume"] = audio.CatchSoundVolume ?? audio.SoundVolume;
        dict["accidentSoundUrl"] = audio.AccidentSoundUrl;
        dict["accidentSoundVolume"] = audio.AccidentSoundVolume ?? audio.SoundVolume;
        dict["duration"] = settings.DisplayDurationMs;

        return await webSocketMessenger.TryAddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(new { fishing = dict }));
    }

    private string GetFishesDirectory() => Path.Combine(webHostEnvironment.WebRootPath, "fishes");

    private static string GetFishSoundKey(FishType fish) =>
        !string.IsNullOrWhiteSpace(fish.ImageFileName)
            ? FishImageHelper.GetBaseName(fish.ImageFileName)
            : SanitizeFileName(fish.Name);

    private static void DeleteExistingSoundFiles(string fishesPath, string soundKey)
    {
        if (string.IsNullOrWhiteSpace(soundKey) || !Directory.Exists(fishesPath)) return;
        // Must match the resolver's lookup variants, or a sound it finds would survive deletion.
        var stems = FishingAudioResolver.GetCandidateStems(soundKey);
        foreach (var filePath in Directory.EnumerateFiles(fishesPath))
        {
            var ext = Path.GetExtension(filePath);
            if (AllowedSoundExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase) &&
                stems.Contains(Path.GetFileNameWithoutExtension(filePath)))
            {
                System.IO.File.Delete(filePath);
            }
        }
    }

    private static List<string> NormalizeCategories(IEnumerable<string>? categories) =>
        (categories ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Select(c => c.Length > 128 ? c[..128] : c)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string SanitizeFileName(string fileName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = string.Join("_", (fileName ?? string.Empty).Split(invalid, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        return sanitized.ToLowerInvariant().Replace(" ", "_");
    }
}
