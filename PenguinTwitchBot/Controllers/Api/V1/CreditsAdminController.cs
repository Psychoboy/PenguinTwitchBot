using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.Overlay.Credits;
using PenguinTwitchBot.Database.Bot.Models.Credits;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record CreditProfileDto(
    Guid Id,
    string Name,
    Guid? ThemeId,
    bool IsDefault,
    CreditsProfileConfig Config);

public sealed record CreditThemeDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsBuiltIn,
    CreditsThemeConfig Config);

public sealed record CreditSessionDto(
    Guid Id,
    DateTime StartedAtUtc,
    DateTime? EndedAtUtc,
    string? Label);

public sealed record CreditEventDto(
    Guid Id,
    string EventType,
    string Username,
    string? DisplayName,
    decimal Amount,
    string? Detail,
    bool IsHidden,
    DateTime OccurredAtUtc);

public sealed record CreditsAdminStateDto(
    string OverlayKey,
    int RetentionDays,
    IReadOnlyList<CreditProfileDto> Profiles,
    IReadOnlyList<CreditThemeDto> Themes,
    IReadOnlyList<CreditSessionDto> Sessions);

public sealed record SaveCreditProfileRequest(
    string Name,
    Guid? ThemeId,
    bool IsDefault,
    CreditsProfileConfig Config);

public sealed record CloneCreditItemRequest(string NewName);
public sealed record ImportCreditJsonRequest(string Json);

public sealed record SaveCreditThemeRequest(
    string Name,
    string? Description,
    CreditsThemeConfig Config);

public sealed record AddManualCreditEventRequest(
    string Username,
    string? DisplayName,
    decimal Amount,
    string? Detail,
    string? EventType);

public sealed record CreditsControlRequest(
    string? ProfileName = null,
    string? SampleMode = null,
    string? WindowOverrideMode = null,
    int? LookbackMinutes = null,
    double? SpeedMultiplier = null);

public sealed record CreditsCheckpointRequest(string? Label = null, string? ProfileName = null);
public sealed record CreditsRetentionRequest(int RetentionDays);

[ApiController]
[Route("api/v1/overlay/credits")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class CreditsAdminController(
    ICreditsService creditsService,
    IOverlaySecurityService overlaySecurityService) : ControllerBase
{
    [HttpGet("state")]
    [ProducesResponseType(typeof(CreditsAdminStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CreditsAdminStateDto>> GetState(CancellationToken cancellationToken)
    {
        var profiles = await creditsService.GetProfilesAsync(cancellationToken);
        var themes = await creditsService.GetThemesAsync(cancellationToken);
        var sessions = await creditsService.GetSessionsAsync(30, cancellationToken);
        var retentionDays = await creditsService.GetRetentionDaysAsync(cancellationToken);
        var overlayKey = await overlaySecurityService.GetOverlayKeyAsync();

        return Ok(new CreditsAdminStateDto(
            overlayKey,
            retentionDays,
            profiles.Select(MapProfile).ToList(),
            themes.Select(MapTheme).ToList(),
            sessions.Select(s => new CreditSessionDto(
                s.Id,
                DateTime.SpecifyKind(s.StartedAtUtc, DateTimeKind.Utc),
                s.EndedAtUtc.HasValue ? DateTime.SpecifyKind(s.EndedAtUtc.Value, DateTimeKind.Utc) : null,
                s.Title)).ToList()));
    }

    [HttpPost("profiles")]
    [ProducesResponseType(typeof(CreditProfileDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreditProfileDto>> CreateProfile([FromBody] SaveCreditProfileRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Profile name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var created = await creditsService.CreateProfileAsync(
            request.Name.Trim(),
            request.ThemeId,
            request.Config,
            request.IsDefault,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, MapProfile(created));
    }

    [HttpPut("profiles/{id:guid}")]
    [ProducesResponseType(typeof(CreditProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CreditProfileDto>> SaveProfile(Guid id, [FromBody] SaveCreditProfileRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Profile name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var saved = await creditsService.SaveProfileAsync(
            id,
            request.Name.Trim(),
            request.ThemeId,
            request.Config,
            request.IsDefault,
            cancellationToken);
        try
        {
            await creditsService.NotifyReloadAsync(saved.Name);
        }
        catch
        {
            // Keep overlay reload notification failures separate from persistence success
        }
        return Ok(MapProfile(saved));
    }

    [HttpPost("profiles/{id:guid}/clone")]
    [ProducesResponseType(typeof(CreditProfileDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreditProfileDto>> CloneProfile(Guid id, [FromBody] CloneCreditItemRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.NewName))
        {
            return Problem(title: "Name required", detail: "New profile name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var cloned = await creditsService.CloneProfileAsync(id, request.NewName.Trim(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, MapProfile(cloned));
    }

    [HttpDelete("profiles/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteProfile(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await creditsService.DeleteProfileAsync(id, cancellationToken);
        if (!deleted)
        {
            return Problem(title: "Cannot delete", detail: "Profile could not be deleted.", statusCode: StatusCodes.Status409Conflict);
        }

        return NoContent();
    }

    [HttpPost("profiles/import")]
    [ProducesResponseType(typeof(CreditProfileDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreditProfileDto>> ImportProfile([FromBody] ImportCreditJsonRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Json))
        {
            return Problem(title: "JSON required", detail: "Paste exported profile JSON.", statusCode: StatusCodes.Status400BadRequest);
        }

        var imported = await creditsService.ImportProfileAsync(request.Json, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, MapProfile(imported));
    }

    [HttpPost("themes")]
    [ProducesResponseType(typeof(CreditThemeDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreditThemeDto>> CreateTheme([FromBody] SaveCreditThemeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Theme name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var created = await creditsService.CreateThemeAsync(
            request.Name.Trim(),
            request.Description,
            request.Config,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, MapTheme(created));
    }

    [HttpPut("themes/{id:guid}")]
    [ProducesResponseType(typeof(CreditThemeDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CreditThemeDto>> SaveTheme(Guid id, [FromBody] SaveCreditThemeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Theme name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var saved = await creditsService.SaveThemeAsync(
            id,
            request.Name.Trim(),
            request.Description,
            request.Config,
            cancellationToken);
        try
        {
            var profiles = await creditsService.GetProfilesAsync(cancellationToken);
            foreach (var profile in profiles.Where(p => p.ThemeId == id))
            {
                await creditsService.NotifyReloadAsync(profile.Name);
            }
        }
        catch
        {
            // Keep overlay reload notification failures separate from persistence success
        }
        return Ok(MapTheme(saved));
    }

    [HttpPost("themes/{id:guid}/clone")]
    [ProducesResponseType(typeof(CreditThemeDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreditThemeDto>> CloneTheme(Guid id, [FromBody] CloneCreditItemRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.NewName))
        {
            return Problem(title: "Name required", detail: "New theme name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var cloned = await creditsService.CloneThemeAsync(id, request.NewName.Trim(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, MapTheme(cloned));
    }

    [HttpPost("themes/{id:guid}/reset")]
    [ProducesResponseType(typeof(CreditThemeDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CreditThemeDto>> ResetTheme(Guid id, CancellationToken cancellationToken)
    {
        var reset = await creditsService.ResetBuiltInThemeAsync(id, cancellationToken);
        if (reset == null)
        {
            return Problem(title: "Not found", detail: "Built-in theme not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(MapTheme(reset));
    }

    [HttpDelete("themes/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTheme(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await creditsService.DeleteThemeAsync(id, cancellationToken);
        if (!deleted)
        {
            return Problem(title: "Cannot delete", detail: "Theme could not be deleted.", statusCode: StatusCodes.Status409Conflict);
        }

        return NoContent();
    }

    [HttpGet("events")]
    [ProducesResponseType(typeof(IReadOnlyList<CreditEventDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CreditEventDto>>> GetEvents(
        [FromQuery] int hours = 24,
        [FromQuery] string? eventType = null,
        CancellationToken cancellationToken = default)
    {
        var endUtc = DateTime.UtcNow;
        var startUtc = endUtc.AddHours(-Math.Clamp(hours, 1, 720));
        var events = await creditsService.GetEventsAsync(startUtc, endUtc, eventType, includeHidden: true, cancellationToken);
        return Ok(events.Select(e => new CreditEventDto(
            e.Id,
            e.EventType,
            e.Username,
            e.DisplayName,
            e.Amount,
            e.Detail,
            e.IsHidden,
            DateTime.SpecifyKind(e.OccurredAtUtc, DateTimeKind.Utc))).ToList());
    }

    [HttpPost("events/manual")]
    [ProducesResponseType(typeof(CreditEventDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreditEventDto>> AddManualEvent([FromBody] AddManualCreditEventRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username))
        {
            return Problem(title: "Username required", detail: "Username is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var created = await creditsService.AddManualEventAsync(
            request.Username.Trim(),
            request.DisplayName?.Trim(),
            request.Amount,
            request.Detail?.Trim(),
            eventType: request.EventType,
            cancellationToken: cancellationToken);

        return StatusCode(StatusCodes.Status201Created, new CreditEventDto(
            created.Id,
            created.EventType,
            created.Username,
            created.DisplayName,
            created.Amount,
            created.Detail,
            created.IsHidden,
            DateTime.SpecifyKind(created.OccurredAtUtc, DateTimeKind.Utc)));
    }

    [HttpPut("events/{id:guid}/hidden")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetEventHidden(Guid id, [FromQuery] bool hidden, CancellationToken cancellationToken)
    {
        await creditsService.SetEventHiddenAsync(id, hidden, cancellationToken);
        return NoContent();
    }

    [HttpDelete("events/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteEvent(Guid id, CancellationToken cancellationToken)
    {
        await creditsService.DeleteEventAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("play")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Play([FromBody] CreditsControlRequest request, CancellationToken cancellationToken)
    {
        await creditsService.PlayAsync(request.ProfileName, request.WindowOverrideMode, request.LookbackMinutes, request.SampleMode, cancellationToken);
        return NoContent();
    }

    [HttpPost("stop")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Stop([FromBody] CreditsControlRequest request)
    {
        await creditsService.StopAsync(request.ProfileName);
        return NoContent();
    }

    [HttpPost("toggle-pause")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> TogglePause([FromBody] CreditsControlRequest request)
    {
        await creditsService.TogglePauseAsync(request.ProfileName);
        return NoContent();
    }

    [HttpPost("restart")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Restart([FromBody] CreditsControlRequest request)
    {
        await creditsService.RestartAsync(request.ProfileName);
        return NoContent();
    }

    [HttpPost("checkpoint")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Checkpoint([FromBody] CreditsCheckpointRequest request, CancellationToken cancellationToken)
    {
        await creditsService.MarkManualCheckpointAsync(request.Label, request.ProfileName, cancellationToken);
        return NoContent();
    }

    [HttpPut("retention")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetRetention([FromBody] CreditsRetentionRequest request, CancellationToken cancellationToken)
    {
        await creditsService.SetRetentionDaysAsync(Math.Clamp(request.RetentionDays, 1, 3650), cancellationToken);
        return NoContent();
    }

    private static CreditProfileDto MapProfile(CreditProfile p) =>
        new(p.Id, p.Name, p.ThemeId, p.IsDefault, CreditsDataBuilder.DeserializeProfileConfig(p.ConfigJson));

    private static CreditThemeDto MapTheme(CreditTheme t) =>
        new(t.Id, t.Name, t.Description, t.IsBuiltIn, CreditsDataBuilder.DeserializeThemeConfig(t.ThemeJson));
}
