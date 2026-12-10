using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Games.UfoClaw;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record UfoClawCompletedGrabDto(
    string WinnerLabel,
    string PrizeSetName,
    string Mode);

public sealed record UfoClawViewerRowDto(
    string Id,
    string Label,
    bool AlreadySelected);

public sealed record UfoClawStateDto(
    bool DropGamesEnabled,
    string OverlayKey,
    bool Busy,
    int EligibleCount,
    string Mode,
    string PrizeSetId,
    bool Visible,
    bool EntriesOpen,
    UfoClawSettings Settings,
    IReadOnlyList<UfoClawViewerRowDto> Viewers,
    UfoClawCompletedGrabDto? CompletedGrab);

public sealed record UfoClawControlRequest(
    string Operation,
    string? Mode = "prizes",
    string? PrizeSetId = "");

public sealed record UfoClawWidgetSettingsPatchRequest(
    bool SoundEnabled,
    double Volume,
    bool Tease,
    int SlipChancePercent,
    int MaxSuspenseDrops,
    bool AutoHide,
    bool PitBackgroundEnabled,
    int LeftSafeGapPixels,
    int RightSafeGapPixels);

[ApiController]
[Route("api/v1/admin/games/ufoclaw")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class UfoClawAdminController(
    IUfoClawService clawService,
    IOverlaySecurityService overlaySecurityService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    ILogger<UfoClawAdminController> logger) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(UfoClawStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UfoClawStateDto>> GetState()
    {
        var doc = await clawService.GetAsync();
        return Ok(await BuildStateAsync(doc));
    }

    [HttpPut("settings")]
    [ProducesResponseType(typeof(UfoClawStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UfoClawStateDto>> SaveSettings([FromBody] UfoClawSettings settings)
    {
        if (settings == null)
        {
            return Problem(
                title: "Invalid settings",
                detail: "UFO Claw settings are required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await clawService.SaveSettingsAsync(settings);
            var doc = await clawService.GetAsync();
            return Ok(await BuildStateAsync(doc));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(
                title: "Invalid UFO Claw settings",
                detail: ex.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPatch("widget-settings")]
    [ProducesResponseType(typeof(UfoClawStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UfoClawStateDto>> PatchWidgetSettings([FromBody] UfoClawWidgetSettingsPatchRequest patch)
    {
        if (patch == null)
        {
            return Problem(
                title: "Invalid widget settings",
                detail: "UFO Claw widget settings are required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            var current = (await clawService.GetAsync()).Settings;
            current.SoundEnabled = patch.SoundEnabled;
            current.Volume = patch.Volume;
            current.Tease = patch.Tease;
            current.SlipChancePercent = patch.SlipChancePercent;
            current.MaxSuspenseDrops = patch.MaxSuspenseDrops;
            current.AutoHide = patch.AutoHide;
            current.PitBackgroundEnabled = patch.PitBackgroundEnabled;
            current.LeftSafeGapPixels = patch.LeftSafeGapPixels;
            current.RightSafeGapPixels = patch.RightSafeGapPixels;

            await clawService.SaveSettingsAsync(current);
            var doc = await clawService.GetAsync();
            return Ok(await BuildStateAsync(doc));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(
                title: "Invalid UFO Claw widget settings",
                detail: ex.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("control")]
    [ProducesResponseType(typeof(UfoClawStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UfoClawStateDto>> Control([FromBody] UfoClawControlRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Operation))
        {
            return Problem(
                title: "Invalid control request",
                detail: "Operation is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await clawService.ControlAsync(
                request.Operation.Trim(),
                string.IsNullOrWhiteSpace(request.Mode) ? "prizes" : request.Mode.Trim(),
                request.PrizeSetId?.Trim() ?? string.Empty);
            var doc = await clawService.GetAsync();
            return Ok(await BuildStateAsync(doc));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Problem(
                title: "UFO Claw control rejected",
                detail: ex.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private async Task<UfoClawStateDto> BuildStateAsync(UfoClawDocument doc)
    {
        var key = await GetOverlayKeySafeAsync();
        var busy = ComputeBusy(doc);
        var eligibleCount = UfoClawService.Eligible(doc).Count;
        doc.Removed.TryGetValue("viewers", out var removedViewers);

        var viewers = doc.Viewers
            .Select(v => new UfoClawViewerRowDto(
                v.Id,
                v.Label,
                removedViewers?.Contains(v.Id) == true))
            .ToList();

        UfoClawCompletedGrabDto? completedGrab = null;
        if (doc.Grab is { Completed: true } grab &&
            grab.WinningIndex >= 0 &&
            grab.WinningIndex < grab.Entries.Count)
        {
            completedGrab = new UfoClawCompletedGrabDto(
                grab.Winner.Label,
                grab.PrizeSetName,
                grab.Mode);
        }

        return new UfoClawStateDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            key,
            busy,
            eligibleCount,
            doc.Mode,
            doc.PrizeSetId,
            doc.Visible,
            doc.EntriesOpen,
            doc.Settings,
            viewers,
            completedGrab);
    }

    private static bool ComputeBusy(UfoClawDocument doc)
    {
        if (doc.Grab is not { } grab) return false;
        var now = DateTimeOffset.UtcNow;
        var animationEnd = grab.StartedAtUtc.AddSeconds(grab.Rules.DurationSeconds);
        if (grab.Completed)
        {
            return now < (grab.CompletedAtUtc ?? animationEnd).AddSeconds(grab.Rules.RevealSeconds);
        }

        return grab.OverlayAnimationAcknowledged &&
            now < (grab.OverlayAnimationAcknowledgedAtUtc ?? animationEnd).AddSeconds(grab.Rules.RevealSeconds);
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
}
