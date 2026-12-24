using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using System.Text.Json;
using static PenguinTwitchBot.Controllers.Api.V1.FishingAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingSettingsAdminController(
    IFishingService fishingService,
    IFishingHelpDataService helpDataService,
    IFishingOverlayDisplaySettingsService overlayDisplaySettingsService,
    IFishingAudioResolver audioResolver,
    IFishingFrenzyService frenzyService,
    IFishingMessageSettingsService messageSettingsService,
    IWebSocketMessenger webSocketMessenger,
    ILogger<FishingSettingsAdminController> logger) : ControllerBase
{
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
            !double.IsFinite(request.RepairCostMultiplier) ||
            !double.IsFinite(request.ExtraCatchChance) ||
            !double.IsFinite(request.PredatorChance))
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
            current.ExtraCatchChance = Math.Clamp(request.ExtraCatchChance, 0.0, 1.0);
            current.PredatorChance = Math.Clamp(request.PredatorChance, 0.0, 1.0);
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
            case "predator":
            {
                var enabledFish = allFish.Where(f => f.Enabled && f.PersonUserId == null).OrderBy(f => f.BaseWeight).ToList();
                var prey = enabledFish.FirstOrDefault() ?? sampleFish;
                var predator = enabledFish.LastOrDefault() ?? sampleFish;
                var rarity = predator?.Rarity ?? FishRarity.Rare;
                var audio = audioResolver.ResolveForCatch(currentSettings, rarity, predator?.ImageFileName);
                var queued = await QueueOverlayCatchAsync(currentSettings, audio, new
                {
                    username = "TestAngler",
                    fishName = predator?.Name ?? "Great Pike",
                    rarity = rarity.ToString(),
                    stars = 2,
                    weight = predator?.BaseWeight ?? 8.5,
                    gold = predator?.BaseGold ?? 90,
                    imageFileName = predator?.ImageFileName ?? string.Empty,
                    eatenFishName = prey?.Name ?? "Minnow",
                    eatenFishImageFileName = prey?.ImageFileName ?? string.Empty,
                    eatenFishRarity = (prey?.Rarity ?? FishRarity.Common).ToString(),
                });
                return queued ? NoContent() : PreviewNotQueued();
            }
            case "doublecatch":
            {
                var picks = allFish.Where(f => f.Enabled).Take(2).ToList();
                var queuedCount = 0;
                for (var i = 0; i < 2; i++)
                {
                    var pick = i < picks.Count ? picks[i] : sampleFish;
                    var rarity = pick?.Rarity ?? FishRarity.Common;
                    var audio = audioResolver.ResolveForCatch(currentSettings, rarity, pick?.ImageFileName);
                    if (await QueueOverlayCatchAsync(currentSettings, audio, new
                    {
                        username = "TestAngler",
                        fishName = pick?.Name ?? (i == 0 ? "Bluegill" : "Trout"),
                        rarity = rarity.ToString(),
                        stars = i + 1,
                        weight = pick?.BaseWeight ?? (1.5 + i),
                        gold = pick?.BaseGold ?? (20 + i * 15),
                        imageFileName = pick?.ImageFileName ?? string.Empty,
                        isExtraCatch = i == 1,
                    }))
                    {
                        queuedCount++;
                    }
                }
                return queuedCount == 2 ? NoContent() : PreviewNotQueued();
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

    private ObjectResult PreviewNotQueued() => Problem(
        title: "Preview not sent",
        detail: "The preview was not queued: no fishing overlay is connected, or the overlay messenger is paused or full.",
        statusCode: StatusCodes.Status409Conflict);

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
}
