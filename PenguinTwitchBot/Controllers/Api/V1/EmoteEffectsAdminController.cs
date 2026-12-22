using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.Overlay.EmoteEffects;
using PenguinTwitchBot.Database.Bot.Models.Overlay;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/overlay/emote-effects")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class EmoteEffectsAdminController(
    IEmoteEffectsService emoteEffects,
    IUnitOfWork unitOfWork,
    IOverlaySecurityService overlaySecurityService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    ILogger<EmoteEffectsAdminController> logger) : ControllerBase
{
    private static readonly IReadOnlyList<EmoteEffectInfoDto> Effects = EmoteEffectKinds.All
        .Select(kind => new EmoteEffectInfoDto(kind, EmoteEffectKinds.DisplayNames[kind], EmoteEffectKinds.CommandFor(kind)))
        .ToList();

    [HttpGet]
    [ProducesResponseType(typeof(EmoteEffectsStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<EmoteEffectsStateDto>> GetState() => Ok(await BuildStateAsync());

    [HttpPut]
    [ProducesResponseType(typeof(EmoteEffectsStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<EmoteEffectsStateDto>> Save([FromBody] EmoteEffectsSettings settings)
    {
        try
        {
            await emoteEffects.SaveSettingsAsync(settings);
            return Ok(await BuildStateAsync());
        }
        catch (ArgumentException ex)
        {
            return Problem(title: "Invalid Emote Effects settings", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("test")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Test([FromBody] EmoteEffectsTestRequest request)
    {
        if (!EmoteEffectKinds.IsKnown(request.Effect))
            return Problem(title: "Unknown effect", detail: "Choose an effect to test.", statusCode: StatusCodes.Status400BadRequest);
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.EmoteEffects))
            return Problem(title: "Emote Effects is off", detail: "Turn on Emote Effects under Features first.", statusCode: StatusCodes.Status409Conflict);

        var emotes = await emoteEffects.ResolveEmotesAsync(EmoteEffectsService.SplitList(request.Emotes ?? ""));
        var spawned = await emoteEffects.SpawnAsync(new EmoteSpawnRequest(request.Effect, emotes, EmoteEffectSources.Test,
            Text: string.IsNullOrWhiteSpace(request.Text) ? "HYPE" : request.Text, IgnoreLimits: true));
        return spawned > 0
            ? NoContent()
            : Problem(title: "Nothing to show", detail: "No emotes were found. Add fallback emotes or pick one to test with.", statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpPost("clear")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Clear()
    {
        await emoteEffects.ClearAsync();
        return NoContent();
    }

    private async Task<EmoteEffectsStateDto> BuildStateAsync()
    {
        var settings = await emoteEffects.GetSettingsAsync();
        var layouts = await unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync();
        var hasWidget = layouts.SelectMany(layout => layout.Widgets)
            .Any(widget => widget.IsEnabled && widget.WidgetType.Equals(EmoteEffectsWidget.Type, StringComparison.OrdinalIgnoreCase));
        return new EmoteEffectsStateDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.EmoteEffects),
            hasWidget,
            await GetOverlayKeySafeAsync(),
            emoteEffects.CurrentSeason(settings),
            settings,
            Effects);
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
