using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Helpers;
using static PenguinTwitchBot.Controllers.Api.V1.FishingAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingFishAdminController(
    IFishingService fishingService,
    IFishingHelpDataService helpDataService,
    IFishingOverlayDisplaySettingsService overlayDisplaySettingsService,
    IFishingAudioResolver audioResolver,
    IFishImageFiles fishImages,
    IUploadLimitSettingsService uploadLimits,
    ILogger<FishingFishAdminController> logger) : ControllerBase
{
    private static readonly string[] AllowedImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".webp"];
    private static readonly string[] AllowedSoundExtensions = [".mp3", ".wav", ".ogg", ".webm"];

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
        return Ok(MapFishDto(fish, overlayDisplay, audioResolver));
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

        var before = (existing.Name, existing.Rarity, existing.BaseWeight, existing.BaseGold,
            Categories: existing.Categories.Select(c => c.Category).Order().ToList());
        existing.Name = request!.Name.Trim();
        existing.Rarity = (FishRarity)request.Rarity;
        existing.BaseWeight = Math.Round(Math.Max(0.0, request.BaseWeight), 2);
        existing.BaseGold = Math.Max(1, request.BaseGold);
        existing.Categories = NormalizeCategories(request.Categories)
            .Select(c => new FishCategory { Id = Guid.NewGuid(), FishTypeId = existing.Id, Category = c })
            .ToList();
        if (existing.PersonUserId == null)
        {
            existing.Enabled = request.Enabled;
        }
        else
        {
            // People fish are switched on and off by the sync; a changed field becomes an override it leaves alone.
            if (existing.Name != before.Name) existing.PersonOverrides |= PersonFishOverrides.Name;
            if (existing.Rarity != before.Rarity) existing.PersonOverrides |= PersonFishOverrides.Rarity;
            if (existing.BaseWeight != before.BaseWeight) existing.PersonOverrides |= PersonFishOverrides.Weight;
            if (existing.BaseGold != before.BaseGold) existing.PersonOverrides |= PersonFishOverrides.Gold;
            if (!existing.Categories.Select(c => c.Category).Order().SequenceEqual(before.Categories))
                existing.PersonOverrides |= PersonFishOverrides.Category;
        }

        await fishingService.UpdateFishType(existing);
        helpDataService.InvalidateCache();
        await UpdateCustomFishSoundVolumeSafeAsync(existing, request.CustomSoundVolumeDb);

        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        return Ok(MapFishDto(existing, overlayDisplay, audioResolver));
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
        if (existing.PersonUserId != null)
        {
            return Problem(title: "People fish", detail: "The sync would make this fish again. Unlink it, or opt the person out on the People Fish tab.", statusCode: StatusCodes.Status400BadRequest);
        }

        await fishingService.DeleteFishType(id);
        helpDataService.InvalidateCache();
        return NoContent();
    }

    [HttpPost("fish/{id:guid}/image")]
    [RequestSizeLimit(UploadLimits.MaxRequestBytes)]
    [ProducesResponseType(typeof(FishTypeAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishTypeAdminDto>> UploadFishImage(Guid id, IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "Invalid upload", detail: "An image file is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (await GetOversizeProblemAsync(file, "Image") is { } oversize)
        {
            return oversize;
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

        var otherFishKeys = await GetOtherFishMediaKeysAsync(fish.Id);

        // Custom audio and its volume override are keyed by the image stem, so keep it unless another fish shares it.
        var oldBase = string.IsNullOrEmpty(fish.ImageFileName) ? null : FishImageHelper.GetBaseName(fish.ImageFileName);
        var baseFileName = !string.IsNullOrWhiteSpace(oldBase) && !otherFishKeys.Contains(oldBase)
            ? oldBase
            : BuildUniqueMediaKey(fish, otherFishKeys);

        try
        {
            await using var stream = file.OpenReadStream();
            fish.ImageFileName = await fishImages.SaveAsync(stream, baseFileName);
            if (fish.PersonUserId != null) fish.PersonOverrides |= PersonFishOverrides.Image;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Fish image upload for {FishId} could not be processed.", fish.Id);
            return Problem(title: "Invalid image", detail: "The image could not be processed. Make sure it is a valid image file.", statusCode: StatusCodes.Status400BadRequest);
        }

        await fishingService.UpdateFishType(fish);
        helpDataService.InvalidateCache();

        if (!string.IsNullOrWhiteSpace(oldBase) &&
            !string.Equals(oldBase, baseFileName, StringComparison.OrdinalIgnoreCase) &&
            !otherFishKeys.Contains(oldBase))
        {
            fishImages.DeleteImageAndVariants(oldBase);
        }

        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        return Ok(MapFishDto(fish, overlayDisplay, audioResolver));
    }

    [HttpPost("fish/{id:guid}/sound")]
    [RequestSizeLimit(UploadLimits.MaxRequestBytes)]
    [ProducesResponseType(typeof(FishTypeAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishTypeAdminDto>> UploadFishSound(Guid id, IFormFile? file, [FromForm] double? volumeDb)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "Invalid upload", detail: "An audio file is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (await GetOversizeProblemAsync(file, "Audio") is { } oversize)
        {
            return oversize;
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
        return Ok(MapFishDto(fish, overlayDisplay, audioResolver));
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

        return Ok(MapFishDto(fish, overlayDisplay, audioResolver));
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

    private string GetFishesDirectory() => fishImages.FishesDirectory;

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

    private async Task<ObjectResult?> GetOversizeProblemAsync(IFormFile file, string kind)
    {
        var limitMb = await uploadLimits.GetMaxUploadSizeMbAsync();
        if (file.Length <= UploadLimits.ToBytes(limitMb))
        {
            return null;
        }

        return Problem(
            title: "File too large",
            detail: $"{kind} file must be {limitMb} MB or smaller. Change it under Media Library → Max Upload Size.",
            statusCode: StatusCodes.Status400BadRequest);
    }
}
