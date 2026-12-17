using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Curling;
using PenguinTwitchBot.Bot.Commands.Games.Golf;
using PenguinTwitchBot.Bot.Commands.Games.Platform;
using PenguinTwitchBot.Bot.Commands.Games.Racing;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/games/drop")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class DropGamesExtendedAdminController(
    IDropGamesSettingsService settingsService,
    IOverlaySecurityService overlaySecurityService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    ICurlingGameService curlingGameService,
    IGolfGameService golfGameService,
    IRacingGameService racingGameService,
    IPlatformRouletteService platformRouletteService,
    ILogger<DropGamesExtendedAdminController> logger) : ControllerBase
{
    private static int _testRacerCounter;

    // ===================== PLATFORMS ROULETTE =====================

    [HttpGet("platform")]
    [ProducesResponseType(typeof(DropGameStateDto<PlatformRouletteGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<PlatformRouletteGameSettings>>> GetPlatform()
    {
        var settings = await settingsService.GetSettingsAsync();
        return Ok(await BuildStateAsync(settings, settings.Platform));
    }

    [HttpPut("platform")]
    [ProducesResponseType(typeof(DropGameStateDto<PlatformRouletteGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<PlatformRouletteGameSettings>>> SavePlatform([FromBody] PlatformRouletteGameSettings payload)
    {
        if (payload == null)
            return Problem(title: "Invalid settings", detail: "Platforms Roulette settings are required.", statusCode: StatusCodes.Status400BadRequest);
        var settings = await settingsService.GetSettingsAsync();
        settings.Platform = payload;
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Platform.GameEnabled)
            await platformRouletteService.ClearSessionQueueAsync();
        return Ok(await BuildStateAsync(settings, settings.Platform));
    }

    [HttpPost("platform/reset")]
    [ProducesResponseType(typeof(DropGameStateDto<PlatformRouletteGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<PlatformRouletteGameSettings>>> ResetPlatform()
    {
        var settings = await settingsService.GetSettingsAsync();
        settings.Platform = new PlatformRouletteGameSettings();
        await settingsService.SaveSettingsAsync(settings);
        await platformRouletteService.ClearSessionQueueAsync();
        return Ok(await BuildStateAsync(settings, settings.Platform));
    }

    [HttpPost("platform/test")]
    [ProducesResponseType(typeof(DropGameTestActionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameTestActionResponse>> TestPlatform([FromBody] DropGameTestActionRequest request)
    {
        var settings = (await settingsService.GetSettingsAsync()).Platform;
        var input = request.EmoteOrImage?.Trim() ?? string.Empty;
        try
        {
            switch (request.Action?.Trim().ToLowerInvariant())
            {
                case "join":
                {
                    await EnsurePlatformRoundOpenAsync(settings);
                    var name = string.IsNullOrWhiteSpace(request.Username) ? "PenguinViewer" : request.Username.Trim();
                    var joined = await platformRouletteService.JoinAsync(BuildTestPlayerArgs(name, input), input);
                    return Ok(joined
                        ? new DropGameTestActionResponse($"{name} hopped on a pad. Watch your /platform.html overlay.", "success")
                        : new DropGameTestActionResponse("Could not join: joining is closed, the round is full, or that name already joined.", "warning"));
                }
                case "add-players":
                {
                    await EnsurePlatformRoundOpenAsync(settings);
                    var count = Math.Clamp(request.Count ?? 12, 1, 100);
                    var added = 0;
                    for (var i = 0; i < count; i++)
                    {
                        var id = Interlocked.Increment(ref _testRacerCounter);
                        if (await platformRouletteService.JoinAsync(BuildTestPlayerArgs($"Tester {id}", input), input)) added++;
                    }
                    return Ok(new DropGameTestActionResponse($"Added {added} test players.", "success"));
                }
                case "start-session":
                {
                    var result = await platformRouletteService.StartSessionAsync(triggeredBy: "Dashboard");
                    return Ok(result.IsQueued
                        ? new DropGameTestActionResponse($"Queued a Platforms Roulette round (position #{result.QueuePosition}).", "info")
                        : new DropGameTestActionResponse($"Started Platforms Roulette. Joining is open for {result.RemainingSeconds} seconds.", "success"));
                }
                case "go":
                    await platformRouletteService.CloseJoiningAsync();
                    return Ok(new DropGameTestActionResponse("Closed joining. The pads start falling now.", "info"));
                case "stop-session":
                {
                    await platformRouletteService.ClearSessionQueueAsync();
                    var stopped = await platformRouletteService.StopSessionAsync("Dashboard");
                    return Ok(stopped != null
                        ? new DropGameTestActionResponse("Stopped the Platforms Roulette round.", "warning")
                        : new DropGameTestActionResponse("No Platforms Roulette round to stop.", "info"));
                }
                default:
                    return Problem(title: "Unknown test action", detail: $"Unknown Platforms Roulette action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
            }
        }
        catch (InvalidOperationException ex)
        {
            return Ok(new DropGameTestActionResponse(ex.Message, "warning"));
        }
    }

    private async Task EnsurePlatformRoundOpenAsync(PlatformRouletteGameSettings settings)
    {
        if (platformRouletteService.GetCurrentSession() == null && settings.GameEnabled)
            await platformRouletteService.StartSessionAsync(triggeredBy: "Dashboard");
    }

    private static CommandEventArgs BuildTestPlayerArgs(string displayName, string input) => new()
    {
        UserId = $"test_{Guid.NewGuid():N}",
        Name = displayName.Replace(" ", "_").ToLowerInvariant(),
        DisplayName = displayName,
        Arg = input,
        Args = [.. input.Split(' ', StringSplitOptions.RemoveEmptyEntries)],
        IsBroadcaster = true,
        FromOwnChannel = true
    };

    // ===================== CURLING / SHUFFLEBOARD =====================

    [HttpGet("curling")]
    [ProducesResponseType(typeof(DropGameStateDto<CurlingGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<CurlingGameSettings>>> GetCurling()
    {
        var settings = await settingsService.GetSettingsAsync();
        return Ok(await BuildStateAsync(settings, settings.Curling));
    }

    [HttpPut("curling")]
    [ProducesResponseType(typeof(DropGameStateDto<CurlingGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<CurlingGameSettings>>> SaveCurling([FromBody] CurlingGameSettings payload)
    {
        if (payload == null)
            return Problem(title: "Invalid settings", detail: "Curling settings are required.", statusCode: StatusCodes.Status400BadRequest);

        var settings = await settingsService.GetSettingsAsync();
        settings.Curling = payload;
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Curling.GameEnabled)
            await curlingGameService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Curling));
    }

    [HttpPost("curling/reset")]
    [ProducesResponseType(typeof(DropGameStateDto<CurlingGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<CurlingGameSettings>>> ResetCurling()
    {
        var settings = await settingsService.GetSettingsAsync();
        settings.Curling = new CurlingGameSettings();
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Curling.GameEnabled)
            await curlingGameService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Curling));
    }

    [HttpPost("curling/test")]
    [ProducesResponseType(typeof(DropGameTestActionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameTestActionResponse>> TestCurling([FromBody] DropGameTestActionRequest request)
    {
        var settings = await settingsService.GetSettingsAsync();
        var user = string.IsNullOrWhiteSpace(request.Username) ? "PenguinViewer" : request.Username.Trim();
        var emote = request.EmoteOrImage?.Trim() ?? string.Empty;
        var power = Math.Clamp(request.Power ?? 50, 1, 100);
        var args = BuildPowerEventArgs(user, power);

        switch (request.Action?.Trim().ToLowerInvariant())
        {
            case "slide":
                await curlingGameService.TriggerCurlingSlideAsync(args, power: power, emoteOrImage: emote, allowDirectUrlOrPath: true);
                return Ok(new DropGameTestActionResponse("Launched test curling stone! Watch your /curling.html overlay.", "info"));

            case "bullseye":
            {
                var savedVariance = settings.Curling.PowerVariancePercent;
                try
                {
                    settings.Curling.PowerVariancePercent = 0.0;
                    await settingsService.SaveSettingsAsync(settings);
                    var targetDist = settings.Curling.SlideDirection == CurlingSlideDirection.CenterTarget
                        ? 50.0
                        : settings.Curling.TargetDistancePercent;
                    var requiredDist = Math.Max(0.01, (targetDist / 100.0) - 0.05);
                    var perfectPower = Math.Clamp(100.0 * Math.Sqrt(0.44 * requiredDist) / 0.76, 1.0, 100.0);
                    await curlingGameService.TriggerCurlingSlideAsync(
                        args,
                        power: perfectPower,
                        emoteOrImage: emote,
                        allowDirectUrlOrPath: true,
                        conditionOverride: CurlingIceCondition.Normal,
                        targetDistanceOverride: targetDist);
                    return Ok(new DropGameTestActionResponse("Launched guaranteed button curling slide!", "success"));
                }
                finally
                {
                    if (settings.Curling.PowerVariancePercent != savedVariance)
                    {
                        settings.Curling.PowerVariancePercent = savedVariance;
                        await settingsService.SaveSettingsAsync(settings);
                    }
                }
            }

            case "start-session":
            {
                var duration = settings.Curling.DefaultSessionDurationSeconds;
                var result = await curlingGameService.StartSessionAsync(duration, triggeredBy: "Dashboard");
                return Ok(result.IsQueued
                    ? new DropGameTestActionResponse($"Queued Curling session (Position #{result.QueuePosition}) behind active game.", "info")
                    : new DropGameTestActionResponse($"Started Curling / Shuffleboard session for {duration} seconds!", "success"));
            }

            case "stop-session":
            {
                var stopped = await curlingGameService.StopSessionAsync(triggeredBy: "Dashboard");
                return Ok(stopped != null
                    ? new DropGameTestActionResponse("Stopped Curling session.", "warning")
                    : new DropGameTestActionResponse("No active or queued Curling session to stop.", "info"));
            }

            default:
                return Problem(title: "Unknown test action", detail: $"Unknown Curling action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    // ===================== GOLF (CHIP & PUTT) =====================

    [HttpGet("golf")]
    [ProducesResponseType(typeof(DropGameStateDto<GolfGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<GolfGameSettings>>> GetGolf()
    {
        var settings = await settingsService.GetSettingsAsync();
        return Ok(await BuildStateAsync(settings, settings.Golf));
    }

    [HttpPut("golf")]
    [ProducesResponseType(typeof(DropGameStateDto<GolfGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<GolfGameSettings>>> SaveGolf([FromBody] GolfGameSettings payload)
    {
        if (payload == null)
            return Problem(title: "Invalid settings", detail: "Golf settings are required.", statusCode: StatusCodes.Status400BadRequest);

        var settings = await settingsService.GetSettingsAsync();
        settings.Golf = payload;
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Golf.GameEnabled)
            await golfGameService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Golf));
    }

    [HttpPost("golf/reset")]
    [ProducesResponseType(typeof(DropGameStateDto<GolfGameSettings>), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameStateDto<GolfGameSettings>>> ResetGolf()
    {
        var settings = await settingsService.GetSettingsAsync();
        settings.Golf = new GolfGameSettings();
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Golf.GameEnabled)
            await golfGameService.ClearSessionQueueAsync();

        return Ok(await BuildStateAsync(settings, settings.Golf));
    }

    [HttpPost("golf/test")]
    [ProducesResponseType(typeof(DropGameTestActionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameTestActionResponse>> TestGolf([FromBody] DropGameTestActionRequest request)
    {
        var settings = await settingsService.GetSettingsAsync();
        var user = string.IsNullOrWhiteSpace(request.Username) ? "PenguinViewer" : request.Username.Trim();
        var emote = request.EmoteOrImage?.Trim() ?? string.Empty;
        var power = Math.Clamp(request.Power ?? 72, 1, 100);
        var args = BuildPowerEventArgs(user, power);

        switch (request.Action?.Trim().ToLowerInvariant())
        {
            case "shot":
                await golfGameService.TriggerGolfShotAsync(args, power: power, emoteOrImage: emote, allowDirectUrlOrPath: true);
                return Ok(new DropGameTestActionResponse("Launched test golf shot! Watch your /golf.html overlay.", "info"));

            case "hole-in-one":
            {
                var savedVariance = settings.Golf.PowerVariancePercent;
                try
                {
                    settings.Golf.PowerVariancePercent = 0.0;
                    await settingsService.SaveSettingsAsync(settings);
                    var targetDist = settings.Golf.SlideDirection == CurlingSlideDirection.CenterTarget
                        ? 50.0
                        : settings.Golf.TargetDistancePercent;
                    var requiredDist = Math.Max(0.05, (targetDist / 100.0) - 0.05);
                    var perfectPower = Math.Clamp(100.0 * Math.Sqrt(0.44 * requiredDist) / 0.76, 1.0, 100.0);
                    await golfGameService.TriggerGolfShotAsync(
                        args,
                        power: perfectPower,
                        emoteOrImage: emote,
                        allowDirectUrlOrPath: true,
                        conditionOverride: GolfGreenCondition.StandardGreen,
                        targetDistanceOverride: targetDist);
                    return Ok(new DropGameTestActionResponse("Launched guaranteed Hole-in-One shot!", "success"));
                }
                finally
                {
                    if (settings.Golf.PowerVariancePercent != savedVariance)
                    {
                        settings.Golf.PowerVariancePercent = savedVariance;
                        await settingsService.SaveSettingsAsync(settings);
                    }
                }
            }

            case "start-session":
            {
                var duration = settings.Golf.DefaultSessionDurationSeconds;
                var result = await golfGameService.StartSessionAsync(duration, triggeredBy: "Dashboard");
                return Ok(result.IsQueued
                    ? new DropGameTestActionResponse($"Queued Golf session (Position #{result.QueuePosition}) behind active game.", "info")
                    : new DropGameTestActionResponse($"Started Golf (Chip & Putt) session for {duration} seconds!", "success"));
            }

            case "stop-session":
            {
                var stopped = await golfGameService.StopSessionAsync(triggeredBy: "Dashboard");
                return Ok(stopped != null
                    ? new DropGameTestActionResponse("Stopped Golf session.", "warning")
                    : new DropGameTestActionResponse("No active or queued Golf session to stop.", "info"));
            }

            default:
                return Problem(title: "Unknown test action", detail: $"Unknown Golf action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    // ===================== RACING =====================

    [HttpGet("racing")]
    [ProducesResponseType(typeof(RacingGameStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RacingGameStateDto>> GetRacing()
    {
        var settings = await settingsService.GetSettingsAsync();
        return Ok(await BuildRacingStateAsync(settings));
    }

    [HttpPut("racing")]
    [ProducesResponseType(typeof(RacingGameStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RacingGameStateDto>> SaveRacing([FromBody] RacingGameSettings payload)
    {
        if (payload == null)
            return Problem(title: "Invalid settings", detail: "Racing settings are required.", statusCode: StatusCodes.Status400BadRequest);

        var settings = await settingsService.GetSettingsAsync();
        settings.Racing = payload;
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Racing.GameEnabled)
            await racingGameService.ClearSessionQueueAsync();

        return Ok(await BuildRacingStateAsync(settings));
    }

    [HttpPost("racing/reset")]
    [ProducesResponseType(typeof(RacingGameStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RacingGameStateDto>> ResetRacing()
    {
        var settings = await settingsService.GetSettingsAsync();
        settings.Racing = new RacingGameSettings();
        await settingsService.SaveSettingsAsync(settings);
        if (!settings.Racing.GameEnabled)
            await racingGameService.ClearSessionQueueAsync();

        return Ok(await BuildRacingStateAsync(settings));
    }

    [HttpPost("racing/test")]
    [ProducesResponseType(typeof(DropGameTestActionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DropGameTestActionResponse>> TestRacing([FromBody] DropGameTestActionRequest request)
    {
        var settings = await settingsService.GetSettingsAsync();
        var emote = request.EmoteOrImage?.Trim() ?? string.Empty;
        var action = request.Action?.Trim().ToLowerInvariant();

        if (action == "stop-session")
        {
            var stopped = await racingGameService.StopSessionAsync(triggeredBy: "Dashboard");
            return Ok(stopped != null
                ? new DropGameTestActionResponse("Stopped active racing session.", "warning")
                : new DropGameTestActionResponse("No active racing session to stop.", "info"));
        }

        if (!settings.Racing.GameEnabled)
        {
            return Ok(new DropGameTestActionResponse("Racing Minigame is currently disabled. Enable it above and save first.", "warning"));
        }

        switch (action)
        {
            case "start-lobby":
            {
                var duration = settings.Racing.LobbyDurationSeconds;
                await racingGameService.StartRaceLobbyAsync(duration, triggeredBy: "Dashboard");
                return Ok(new DropGameTestActionResponse($"Opened {duration}s Race Lobby! Watch your /racing.html overlay.", "success"));
            }

            case "join-racer":
            {
                var token = await racingGameService.TriggerJoinRaceAsync(BuildTestRacerArgs(emote), emote, allowDirectUrlOrPath: true);
                return Ok(!string.IsNullOrEmpty(token)
                    ? new DropGameTestActionResponse("Added test racer to starting grid!", "info")
                    : new DropGameTestActionResponse("Could not add test racer. Open a race lobby first.", "warning"));
            }

            case "solo-timetrial":
                await racingGameService.TriggerSoloTimeTrialAsync(BuildTestRacerArgs(emote), emote, allowDirectUrlOrPath: true);
                return Ok(new DropGameTestActionResponse("Launched Solo Time Trial hot lap! Watch your /racing.html overlay.", "info"));

            case "add-racers":
            {
                var count = Math.Clamp(request.RacerCount ?? 14, 2, 40);
                var autoLaunch = request.AutoLaunch ?? false;
                var added = await racingGameService.AddTestRacersAsync(count, emote, autoLaunch);
                return Ok(new DropGameTestActionResponse($"Added {added} test racers! {(autoLaunch ? "Race launched immediately!" : "Ready on grid.")}", "success"));
            }

            case "quick-heats":
            {
                var count = Math.Max(14, settings.Racing.MaxRacersPerHeat * 2);
                var added = await racingGameService.AddTestRacersAsync(count, emote, autoLaunch: true);
                return Ok(new DropGameTestActionResponse($"Quick Test: Launched tournament with {added} racers across multiple heats!", "success"));
            }

            case "quick-single":
            {
                var count = Math.Min(6, settings.Racing.MaxRacersPerHeat);
                var added = await racingGameService.AddTestRacersAsync(count, emote, autoLaunch: true);
                return Ok(new DropGameTestActionResponse($"Quick Test: Launched single final race with {added} racers!", "success"));
            }

            case "quick-derby":
            {
                await racingGameService.AddTestRacersAsync(
                    8,
                    emote,
                    autoLaunch: true,
                    gameModeOverride: RacingGameMode.DestructionDerby,
                    trackTypeOverride: RacingTrackType.DerbyBowl);
                return Ok(new DropGameTestActionResponse("Quick Test: Launched 8-Car Demolition Derby! Watch your overlay.", "success"));
            }

            default:
                return Problem(title: "Unknown test action", detail: $"Unknown Racing action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private async Task<DropGameStateDto<TSettings>> BuildStateAsync<TSettings>(DropGamesSettings all, TSettings gameSettings)
    {
        var key = await GetOverlayKeySafeAsync();
        var themes = all.Themes.Select(t => new DropThemeSummaryDto(t.Id, t.Name, t.IsStock)).ToList();
        return new DropGameStateDto<TSettings>(featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames), key, themes, gameSettings);
    }

    private async Task<RacingGameStateDto> BuildRacingStateAsync(DropGamesSettings all)
    {
        var key = await GetOverlayKeySafeAsync();
        var themes = all.Themes.Select(t => new DropThemeSummaryDto(t.Id, t.Name, t.IsStock)).ToList();
        return new RacingGameStateDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            key,
            themes,
            all.Racing,
            new RacingMessageSettings());
    }

    private async Task<string> GetOverlayKeySafeAsync()
    {
        try
        {
            return await overlaySecurityService.GetOverlayKeyAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch overlay security key.");
            return string.Empty;
        }
    }

    private static CommandEventArgs BuildPowerEventArgs(string username, int power) => new()
    {
        Name = username.ToLowerInvariant(),
        DisplayName = username,
        Args = [power.ToString()],
        Arg = power.ToString(),
        IsBroadcaster = true,
        FromOwnChannel = true
    };

    private static CommandEventArgs BuildTestRacerArgs(string emote)
    {
        var id = Interlocked.Increment(ref _testRacerCounter);
        return new()
        {
            UserId = $"test-user-{id}",
            Name = id == 1 ? "streamer" : $"racer_{id}",
            DisplayName = id == 1 ? "Streamer" : $"Racer {id}",
            Args = [emote],
            Arg = emote,
            IsBroadcaster = true,
            FromOwnChannel = true
        };
    }
}
