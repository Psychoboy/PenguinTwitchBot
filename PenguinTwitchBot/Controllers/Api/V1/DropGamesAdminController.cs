using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Balloon;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record DropThemeSummaryDto(string Id, string Name, bool IsStock);

public sealed record DropGameStateDto<TSettings>(
    bool DropGamesEnabled,
    string OverlayKey,
    IReadOnlyList<DropThemeSummaryDto> Themes,
    TSettings Settings);

public sealed record DropGameTestActionRequest(
    string Action,
    string? Username = null,
    string? EmoteOrImage = null,
    string? Size = null,
    string? Speed = null,
    string? Pattern = null,
    int? Count = null,
    int? Power = null,
    int? RacerCount = null,
    bool? AutoLaunch = null);

public sealed record DropGameTestActionResponse(
    string Message,
    string Severity = "info");

[ApiController]
[Route("api/v1/admin/games/drop")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class DropGamesAdminController(
    IDropGamesSettingsService settingsService,
    IOverlaySecurityService overlaySecurityService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IParachuteDropService parachuteDropService,
    IPlinkoDropService plinkoDropService,
    IBalloonAscentService balloonAscentService,
    ILogger<DropGamesAdminController> logger) : ControllerBase
{
    // ===================== PARACHUTE DROP =====================

    [HttpGet("parachute")]
    [ProducesResponseType(typeof(DropGameStateDto<ParachuteGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<ParachuteGameSettings>>> GetParachute()
    {
        var settings = await settingsService.GetSettingsAsync();
        NormalizeParachuteSettings(settings.Parachute);
        return Ok(await BuildStateAsync(settings, settings.Parachute));
    }

    [HttpPut("parachute")]
    [ProducesResponseType(typeof(DropGameStateDto<ParachuteGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<ParachuteGameSettings>>> SaveParachute([FromBody] ParachuteGameSettings payload)
    {
        if (payload == null)
            return Problem(title: "Invalid settings", detail: "Parachute settings are required.", statusCode: StatusCodes.Status400BadRequest);

        var settings = await settingsService.GetSettingsAsync();
        NormalizeParachuteSettings(payload);
        settings.Parachute = payload;
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Parachute.GameEnabled)
            await parachuteDropService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Parachute));
    }

    [HttpPost("parachute/reset")]
    [ProducesResponseType(typeof(DropGameStateDto<ParachuteGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<ParachuteGameSettings>>> ResetParachute()
    {
        var settings = await settingsService.GetSettingsAsync();
        settings.Parachute = new ParachuteGameSettings();
        NormalizeParachuteSettings(settings.Parachute);
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Parachute.GameEnabled)
            await parachuteDropService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Parachute));
    }

    [HttpPost("parachute/test")]
    [ProducesResponseType(typeof(DropGameTestActionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameTestActionResponse>> TestParachute([FromBody] DropGameTestActionRequest request)
    {
        var settings = await settingsService.GetSettingsAsync();
        var user = string.IsNullOrWhiteSpace(request.Username) ? "PenguinViewer" : request.Username.Trim();
        var emote = request.EmoteOrImage?.Trim() ?? string.Empty;
        var args = BuildTestEventArgs(user, emote);
        var targetCenter = parachuteDropService.GetCurrentSession()?.TargetCenterX ?? settings.Parachute.TargetCenterX;

        switch (request.Action?.Trim().ToLowerInvariant())
        {
            case "drop":
                await parachuteDropService.TriggerParachuteDropAsync(args, emote, allowDirectUrlOrPath: true);
                return Ok(new DropGameTestActionResponse("Launched test Parachute Drop! Watch your /parachute.html overlay.", "info"));

            case "bullseye":
                await parachuteDropService.TriggerParachuteDropAsync(
                    args,
                    emote,
                    forcedStartX: targetCenter,
                    forcedWindAccelX: 0.0,
                    allowDirectUrlOrPath: true);
                return Ok(new DropGameTestActionResponse("Launched guaranteed 100 pts center Parachute Drop!", "success"));

            case "combo-droplets":
                await parachuteDropService.TriggerParachuteDropAsync(
                    args,
                    emote,
                    forcedStartX: targetCenter,
                    forcedWindAccelX: 0.0,
                    allowDirectUrlOrPath: true);
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(900);
                        await parachuteDropService.SpawnDropletsAsync(new DropletSpawnRequest
                        {
                            Count = 6,
                            SizePreset = "Large",
                            SpeedPreset = "Fast",
                            SpawnPattern = "Targeted",
                            KnockbackMultiplier = 1.4,
                            EmoteOrImage = emote,
                            AllowDirectUrlOrPath = true,
                            TriggeredByUser = user
                        });
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Failed to spawn test droplets collision barrage");
                    }
                });
                return Ok(new DropGameTestActionResponse("Launched Parachute Drop + Targeted Droplet Collision barrage!", "info"));

            case "droplets-default":
                await parachuteDropService.SpawnDropletsAsync(new DropletSpawnRequest
                {
                    Count = settings.Parachute.DefaultDropletCount,
                    SizePreset = settings.Parachute.DefaultDropletSize,
                    AllowedRandomSizes = settings.Parachute.DefaultDropletRandomSizes,
                    SpeedPreset = settings.Parachute.DefaultDropletSpeed,
                    SpawnPattern = settings.Parachute.DefaultDropletPattern,
                    KnockbackMultiplier = settings.Parachute.DefaultKnockbackMultiplier,
                    EmoteOrImage = emote,
                    AllowDirectUrlOrPath = true,
                    TriggeredByUser = user
                });
                return Ok(new DropGameTestActionResponse("Spawned interactive droplets on Parachute overlay!", "info"));

            case "droplets-custom":
            {
                var count = Math.Clamp(request.Count ?? 4, 1, 30);
                var size = string.IsNullOrWhiteSpace(request.Size) ? "Medium" : request.Size;
                var speed = string.IsNullOrWhiteSpace(request.Speed) ? "Normal" : request.Speed;
                var pattern = string.IsNullOrWhiteSpace(request.Pattern) ? "Targeted" : request.Pattern;
                await parachuteDropService.SpawnDropletsAsync(new DropletSpawnRequest
                {
                    Count = count,
                    SizePreset = size,
                    SpeedPreset = speed,
                    SpawnPattern = pattern,
                    KnockbackMultiplier = 1.25,
                    EmoteOrImage = emote,
                    AllowDirectUrlOrPath = true,
                    TriggeredByUser = user
                });
                return Ok(new DropGameTestActionResponse($"Spawned {count}x {size}/{speed} ({pattern}) droplets!", "info"));
            }

            case "rocket-single":
                await parachuteDropService.FireRocketsAsync(new RocketFireRequest
                {
                    Count = 1,
                    Pattern = "Targeted",
                    TriggeredByUser = user
                });
                return Ok(new DropGameTestActionResponse("Fired test rocket on Parachute overlay!", "info"));

            case "rocket-barrage":
                await parachuteDropService.FireRocketsAsync(new RocketFireRequest
                {
                    Count = 6,
                    Pattern = "Barrage",
                    TriggeredByUser = user
                });
                return Ok(new DropGameTestActionResponse("Fired 6x rocket barrage on Parachute overlay!", "info"));

            case "combo-rocket":
            {
                var token = await parachuteDropService.TriggerParachuteDropAsync(args, emote, allowDirectUrlOrPath: true);
                if (!string.IsNullOrEmpty(token))
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await Task.Delay(500);
                            await parachuteDropService.FireRocketsAsync(new RocketFireRequest
                            {
                                Count = 1,
                                Pattern = "Targeted",
                                TargetUser = user,
                                TriggeredByUser = user
                            });
                        }
                        catch (Exception ex)
                        {
                            logger.LogError(ex, "Failed to fire test rocket intercept");
                        }
                    });
                }
                return Ok(new DropGameTestActionResponse("Launched Parachute Drop + Rocket Intercept!", "info"));
            }

            case "head-on-bounce":
            {
                var p1 = new CommandEventArgs { Name = "drop_alpha", DisplayName = "DropAlpha", Arg = emote, IsBroadcaster = true, UserId = "test_player_1" };
                var p2 = new CommandEventArgs { Name = "drop_beta", DisplayName = "DropBeta", Arg = emote, IsBroadcaster = true, UserId = "test_player_2" };
                await parachuteDropService.TriggerParachuteDropAsync(p1, emote, forcedStartX: Math.Max(0.12, targetCenter - 0.16), forcedWindAccelX: 0.0, allowDirectUrlOrPath: true, forcedInitialVx: 0.22, forcedTargetCenterX: targetCenter);
                await parachuteDropService.TriggerParachuteDropAsync(p2, emote, forcedStartX: Math.Min(0.88, targetCenter + 0.16), forcedWindAccelX: 0.0, allowDirectUrlOrPath: true, forcedInitialVx: -0.22, forcedTargetCenterX: targetCenter);
                return Ok(new DropGameTestActionResponse("Launched 2 parachuters on a mid-air head-on collision course!", "info"));
            }

            case "upward-fountain":
                await parachuteDropService.TriggerParachuteDropAsync(args, emote, forcedStartX: targetCenter, forcedWindAccelX: 0.0, allowDirectUrlOrPath: true, forcedTargetCenterX: targetCenter);
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(900);
                        await parachuteDropService.SpawnDropletsAsync(new DropletSpawnRequest
                        {
                            Count = 4,
                            SizePreset = "Giant",
                            SpeedPreset = "Fast",
                            SpawnPattern = "Fountain",
                            KnockbackMultiplier = 2.5,
                            EmoteOrImage = emote,
                            AllowDirectUrlOrPath = true,
                            TriggeredByUser = user
                        });
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Failed to spawn upward fountain droplets");
                    }
                });
                return Ok(new DropGameTestActionResponse("Launched Parachute Drop + Upward Fountain Knockup barrage!", "info"));

            case "start-session":
            {
                var duration = settings.Parachute.DefaultSessionDurationSeconds;
                var result = await parachuteDropService.StartSessionAsync(duration, triggeredBy: "Dashboard");
                return Ok(result.IsQueued
                    ? new DropGameTestActionResponse($"Queued Parachute Drop session (Position #{result.QueuePosition}) behind active game.", "info")
                    : new DropGameTestActionResponse($"Started Parachute Drop session for {duration} seconds!", "success"));
            }

            case "stop-session":
            {
                var stopped = await parachuteDropService.StopSessionAsync(triggeredBy: "Dashboard");
                return Ok(stopped != null
                    ? new DropGameTestActionResponse("Stopped Parachute Drop session.", "warning")
                    : new DropGameTestActionResponse("No active or queued Parachute Drop session to stop.", "info"));
            }

            default:
                return Problem(title: "Unknown test action", detail: $"Unknown Parachute action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    // ===================== PLINKO BOUNCE =====================

    [HttpGet("plinko")]
    [ProducesResponseType(typeof(DropGameStateDto<PlinkoGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<PlinkoGameSettings>>> GetPlinko()
    {
        var settings = await settingsService.GetSettingsAsync();
        return Ok(await BuildStateAsync(settings, settings.Plinko));
    }

    [HttpPut("plinko")]
    [ProducesResponseType(typeof(DropGameStateDto<PlinkoGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<PlinkoGameSettings>>> SavePlinko([FromBody] PlinkoGameSettings payload)
    {
        if (payload == null)
            return Problem(title: "Invalid settings", detail: "Plinko settings are required.", statusCode: StatusCodes.Status400BadRequest);
        if (payload.Buckets == null || payload.Buckets.Count < 2)
            return Problem(title: "Invalid buckets", detail: "Plinko requires at least 2 prize buckets.", statusCode: StatusCodes.Status400BadRequest);

        var settings = await settingsService.GetSettingsAsync();
        settings.Plinko = payload;
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Plinko.GameEnabled)
            await plinkoDropService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Plinko));
    }

    [HttpPost("plinko/reset")]
    [ProducesResponseType(typeof(DropGameStateDto<PlinkoGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<PlinkoGameSettings>>> ResetPlinko()
    {
        var settings = await settingsService.GetSettingsAsync();
        settings.Plinko = new PlinkoGameSettings();
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Plinko.GameEnabled)
            await plinkoDropService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Plinko));
    }

    [HttpGet("plinko/default-buckets")]
    [ProducesResponseType(typeof(List<PlinkoBucket>), StatusCodes.Status200OK)]
    public ActionResult<List<PlinkoBucket>> GetDefaultPlinkoBuckets() =>
        Ok(PlinkoGameSettings.CreateDefaultBuckets());

    [HttpPost("plinko/test")]
    [ProducesResponseType(typeof(DropGameTestActionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameTestActionResponse>> TestPlinko([FromBody] DropGameTestActionRequest request)
    {
        var settings = await settingsService.GetSettingsAsync();
        var user = string.IsNullOrWhiteSpace(request.Username) ? "PenguinViewer" : request.Username.Trim();
        var emote = request.EmoteOrImage?.Trim() ?? string.Empty;
        var args = BuildTestEventArgs(user, emote);

        switch (request.Action?.Trim().ToLowerInvariant())
        {
            case "drop":
                await plinkoDropService.TriggerPlinkoDropAsync(args, emote, allowDirectUrlOrPath: true);
                return Ok(new DropGameTestActionResponse("Launched test Plinko token! Watch your /plinko.html overlay.", "info"));

            case "jackpot":
            {
                var bestWinIdx = settings.Plinko.Buckets
                    .Select((b, idx) => (b, idx))
                    .Where(x => x.b.IsWin)
                    .OrderByDescending(x => x.b.Score)
                    .Select(x => (int?)x.idx)
                    .FirstOrDefault();

                if (!bestWinIdx.HasValue)
                    return Ok(new DropGameTestActionResponse("No winning buckets are currently configured in Plinko settings.", "warning"));

                await plinkoDropService.TriggerPlinkoDropAsync(args, emote, forcedBucketIndex: bestWinIdx.Value, allowDirectUrlOrPath: true);
                return Ok(new DropGameTestActionResponse("Launched guaranteed Winning Bucket Plinko token!", "success"));
            }

            case "start-session":
            {
                var duration = settings.Plinko.DefaultSessionDurationSeconds;
                var result = await plinkoDropService.StartSessionAsync(duration, triggeredBy: "Dashboard");
                return Ok(result.IsQueued
                    ? new DropGameTestActionResponse($"Queued Plinko Bounce session (Position #{result.QueuePosition}) behind active game.", "info")
                    : new DropGameTestActionResponse($"Started Plinko Bounce session for {duration} seconds!", "success"));
            }

            case "stop-session":
            {
                var stopped = await plinkoDropService.StopSessionAsync(triggeredBy: "Dashboard");
                return Ok(stopped != null
                    ? new DropGameTestActionResponse("Stopped Plinko Bounce session.", "warning")
                    : new DropGameTestActionResponse("No active or queued Plinko Bounce session to stop.", "info"));
            }

            default:
                return Problem(title: "Unknown test action", detail: $"Unknown Plinko action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    // ===================== BALLOON ASCENT =====================

    [HttpGet("balloon")]
    [ProducesResponseType(typeof(DropGameStateDto<BalloonAscentGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<BalloonAscentGameSettings>>> GetBalloon()
    {
        var settings = await settingsService.GetSettingsAsync();
        return Ok(await BuildStateAsync(settings, settings.Balloon));
    }

    [HttpPut("balloon")]
    [ProducesResponseType(typeof(DropGameStateDto<BalloonAscentGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<BalloonAscentGameSettings>>> SaveBalloon([FromBody] BalloonAscentGameSettings payload)
    {
        if (payload == null)
            return Problem(title: "Invalid settings", detail: "Balloon settings are required.", statusCode: StatusCodes.Status400BadRequest);

        var settings = await settingsService.GetSettingsAsync();
        settings.Balloon = payload;
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Balloon.GameEnabled)
            await balloonAscentService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Balloon));
    }

    [HttpPost("balloon/reset")]
    [ProducesResponseType(typeof(DropGameStateDto<BalloonAscentGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<BalloonAscentGameSettings>>> ResetBalloon()
    {
        var settings = await settingsService.GetSettingsAsync();
        settings.Balloon = new BalloonAscentGameSettings();
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Balloon.GameEnabled)
            await balloonAscentService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Balloon));
    }

    [HttpPost("balloon/test")]
    [ProducesResponseType(typeof(DropGameTestActionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameTestActionResponse>> TestBalloon([FromBody] DropGameTestActionRequest request)
    {
        var settings = await settingsService.GetSettingsAsync();
        var user = string.IsNullOrWhiteSpace(request.Username) ? "PenguinViewer" : request.Username.Trim();
        var emote = request.EmoteOrImage?.Trim() ?? string.Empty;
        var args = BuildTestEventArgs(user, emote);

        switch (request.Action?.Trim().ToLowerInvariant())
        {
            case "ascent":
            {
                var token = await balloonAscentService.TriggerBalloonAscentAsync(args, emote, allowDirectUrlOrPath: true);
                return Ok(string.IsNullOrEmpty(token)
                    ? new DropGameTestActionResponse("Balloon Ascent is disabled and no timed round is active.", "warning")
                    : new DropGameTestActionResponse("Launched test Balloon Ascent! Watch your /balloon.html overlay.", "info"));
            }

            case "bullseye":
            {
                var targetCenter = balloonAscentService.GetCurrentSession()?.TargetCenterX ?? settings.Balloon.TargetCenterX;
                var token = await balloonAscentService.TriggerBalloonAscentAsync(
                    args,
                    emote,
                    forcedStartX: targetCenter,
                    allowDirectUrlOrPath: true,
                    forcedInitialVx: 0.0,
                    forcedTargetCenterX: targetCenter);
                return Ok(string.IsNullOrEmpty(token)
                    ? new DropGameTestActionResponse("Balloon Ascent is disabled and no timed round is active.", "warning")
                    : new DropGameTestActionResponse("Launched guaranteed 100 pts center Balloon Ascent!", "success"));
            }

            case "hazard-wave":
            {
                var hazards = await balloonAscentService.SpawnHazardsAsync(new BalloonHazardSpawnRequest
                {
                    Pattern = "TopRain",
                    HazardType = "Random",
                    Count = 6,
                    EmoteOrImage = settings.Balloon.DefaultHazardEmote,
                    TriggeredBy = user
                });
                return Ok(hazards.Count == 0
                    ? new DropGameTestActionResponse("No hazards spawned. Balloon Ascent may be disabled, inactive, or have hazards disabled.", "warning")
                    : new DropGameTestActionResponse($"Spawned {hazards.Count} hazards on Balloon overlay!", "info"));
            }

            case "combo-dart":
            {
                var token = await balloonAscentService.TriggerBalloonAscentAsync(args, emote, allowDirectUrlOrPath: true);
                if (string.IsNullOrEmpty(token))
                    return Ok(new DropGameTestActionResponse("Balloon Ascent is disabled and no timed round is active.", "warning"));

                await Task.Delay(600);
                var hazards = await balloonAscentService.SpawnHazardsAsync(new BalloonHazardSpawnRequest
                {
                    Pattern = "Targeted",
                    HazardType = "DartPop",
                    Count = 2,
                    TargetDropToken = token,
                    TriggeredBy = user
                });
                return Ok(hazards.Count == 0
                    ? new DropGameTestActionResponse("The balloon launched, but the dart intercept did not spawn. Check that darts are enabled and the round is still active.", "warning")
                    : new DropGameTestActionResponse("Launched Balloon Ascent + Dart Intercept combo!", "info"));
            }

            case "start-session":
            {
                var duration = settings.Balloon.DefaultSessionDurationSeconds;
                var result = await balloonAscentService.StartSessionAsync(duration, triggeredBy: "Dashboard");
                return Ok(result.IsQueued
                    ? new DropGameTestActionResponse($"Queued Balloon Ascent session (Position #{result.QueuePosition}) behind active game.", "info")
                    : new DropGameTestActionResponse($"Started Balloon Ascent session for {duration} seconds!", "success"));
            }

            case "stop-session":
            {
                var stopped = await balloonAscentService.StopSessionAsync(triggeredBy: "Dashboard");
                return Ok(stopped != null
                    ? new DropGameTestActionResponse("Stopped Balloon Ascent session.", "warning")
                    : new DropGameTestActionResponse("No active or queued Balloon Ascent session to stop.", "info"));
            }

            default:
                return Problem(title: "Unknown test action", detail: $"Unknown Balloon action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private async Task<DropGameStateDto<TSettings>> BuildStateAsync<TSettings>(DropGamesSettings all, TSettings gameSettings)
    {
        var key = string.Empty;
        try
        {
            key = await overlaySecurityService.GetOverlayKeyAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch overlay security key.");
        }

        var themes = all.Themes
            .Select(t => new DropThemeSummaryDto(t.Id, t.Name, t.IsStock))
            .ToList();

        return new DropGameStateDto<TSettings>(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            key,
            themes,
            gameSettings);
    }

    private static void NormalizeParachuteSettings(ParachuteGameSettings parachute)
    {
        if (parachute.DefaultDropletRandomSizes == null || parachute.DefaultDropletRandomSizes.Count == 0)
        {
            parachute.DefaultDropletRandomSizes = ["Small", "Medium", "Large", "Giant"];
        }
    }

    private static CommandEventArgs BuildTestEventArgs(string username, string emote) => new()
    {
        Name = username.ToLowerInvariant(),
        DisplayName = username,
        Arg = emote,
        IsBroadcaster = true,
        FromOwnChannel = true
    };
}
