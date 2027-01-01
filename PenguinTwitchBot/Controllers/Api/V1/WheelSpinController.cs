using System.Text.RegularExpressions;
using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.WheelSpin;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Database.Bot.Models.Wheel;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/wheels")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed partial class WheelSpinController(
    IWheelService wheelService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IOverlaySecurityService overlaySecurityService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(WheelsStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WheelsStateDto>> GetState()
    {
        var wheels = await wheelService.GetWheels();
        var key = await overlaySecurityService.GetOverlayKeyAsync();
        var overlayUrl = $"/wheel.html?key={Uri.EscapeDataString(key)}";

        return Ok(new WheelsStateDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame),
            overlayUrl,
            MapSettings(await wheelService.GetSettings()),
            wheels.Select(MapWheel).ToList()));
    }

    [HttpPut("settings")]
    [ProducesResponseType(typeof(WheelSpinSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WheelSpinSettingsDto>> SaveSettings([FromBody] WheelSpinSettingsDto request)
    {
        if (request.SpinSeconds is not (>= 3 and <= 60) ||
            request.Volume is not (>= 0 and <= 1) ||
            request.AutoHideSeconds is not (>= 1 and <= 60))
        {
            return Problem(
                title: "Invalid settings",
                detail: "Spin duration must be 3 to 60 seconds, auto-hide delay 1 to 60 seconds, and volume 0 to 1.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        await wheelService.SaveSettings(new WheelSpinSettings
        {
            SpinSeconds = request.SpinSeconds,
            SoundEnabled = request.SoundEnabled,
            Volume = request.Volume,
            AutoHide = request.AutoHide,
            AutoHideSeconds = request.AutoHideSeconds
        });
        return Ok(request);
    }

    [HttpPost]
    [ProducesResponseType(typeof(WheelDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<WheelDto>> Create([FromBody] SaveWheelRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.WinningMessage))
        {
            return Problem(title: "Invalid wheel", detail: "Wheel name and winning message are required.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (!HasValidColors(request)) return InvalidColor();

        var wheel = new Wheel
        {
            Name = request.Name.Trim(),
            WinningMessage = request.WinningMessage.Trim(),
            RemoveWinners = request.RemoveWinners,
            Properties = MapSlices(request)
        };

        await wheelService.AddWheel(wheel);
        return StatusCode(StatusCodes.Status201Created, MapWheel(wheel));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(WheelDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WheelDto>> Update(Guid id, [FromBody] SaveWheelRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.WinningMessage))
        {
            return Problem(title: "Invalid wheel", detail: "Wheel name and winning message are required.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (!HasValidColors(request)) return InvalidColor();

        var wheels = await wheelService.GetWheels();
        var existing = wheels.FirstOrDefault(w => w.Id == id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Wheel not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var properties = MapSlices(request, existing.Properties);
        var toDelete = existing.Properties.Except(properties).ToList();

        existing.Name = request.Name.Trim();
        existing.WinningMessage = request.WinningMessage.Trim();
        existing.RemoveWinners = request.RemoveWinners;
        existing.Properties = properties;

        await wheelService.SaveWheel(existing);
        if (toDelete.Count > 0)
        {
            await wheelService.DeleteProperties(toDelete);
        }

        return Ok(MapWheel(existing));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var wheels = await wheelService.GetWheels();
        var existing = wheels.FirstOrDefault(w => w.Id == id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Wheel not found.", statusCode: StatusCodes.Status404NotFound);
        }

        await wheelService.DeleteWheel(existing);
        return NoContent();
    }

    [HttpPost("{id:guid}/show")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Show(Guid id)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        var wheels = await wheelService.GetWheels();
        var wheel = wheels.FirstOrDefault(w => w.Id == id);
        if (wheel == null)
        {
            return Problem(title: "Not found", detail: "Wheel not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return await wheelService.ShowWheel(wheel) ? NoContent() : NothingEligible();
    }

    [HttpPost("{id:guid}/reset-winners")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetWinners(Guid id)
    {
        await wheelService.ResetWinners(id);
        return NoContent();
    }

    [HttpPost("show-preview")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ShowPreview([FromBody] SaveWheelRequest request)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        if (!HasValidColors(request)) return InvalidColor();

        var wheel = new Wheel
        {
            Name = request.Name?.Trim() ?? string.Empty,
            WinningMessage = request.WinningMessage?.Trim() ?? string.Empty,
            RemoveWinners = request.RemoveWinners,
            Properties = MapSlices(request)
        };

        return await wheelService.ShowWheel(wheel) ? NoContent() : NothingEligible();
    }

    [HttpPost("spin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Spin()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        return await wheelService.SpinWheel() ? NoContent() : NothingEligible();
    }

    [HttpPost("hide")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Hide()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        wheelService.HideWheel();
        return NoContent();
    }

    [HttpPost("viewer/open")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> OpenViewerWheel()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        await wheelService.OpenNameWheel();
        return NoContent();
    }

    [HttpPost("viewer/show")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ShowViewerWheel()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        await wheelService.ShowNameWheel();
        return NoContent();
    }

    [HttpPost("viewer/spin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SpinViewerWheel()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        await wheelService.SpinNameWheel();
        return NoContent();
    }

    [HttpPost("viewer/close")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult CloseViewerWheel()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        wheelService.CloseNameWheel();
        return NoContent();
    }

    private ObjectResult InvalidColor() =>
        Problem(title: "Invalid wheel", detail: "Slice colors must be six-digit hex colors, such as #2ec4b6.", statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult NothingEligible() =>
        Problem(title: "No slices available", detail: "Show a wheel with at least one enabled slice, or reset its winners.", statusCode: StatusCodes.Status409Conflict);

    private static bool HasValidColors(SaveWheelRequest request) =>
        (request.Properties ?? []).All(p => string.IsNullOrEmpty(p.BackgroundColor) || HexColorRegex().IsMatch(p.BackgroundColor));

    private static List<WheelProperty> MapSlices(SaveWheelRequest request, List<WheelProperty>? existing = null) =>
        (request.Properties ?? [])
            .Where(p => !string.IsNullOrWhiteSpace(p.Label))
            .Select((p, index) =>
            {
                var slice = existing?.FirstOrDefault(e => e.Id == p.Id) ?? new WheelProperty();
                slice.Label = p.Label.Trim();
                slice.Weight = Math.Max(0.1f, p.Weight);
                slice.Order = index;
                slice.Enabled = p.Enabled;
                slice.BackgroundColor = string.IsNullOrEmpty(p.BackgroundColor) ? null : p.BackgroundColor;
                return slice;
            })
            .ToList();

    private static WheelSpinSettingsDto MapSettings(WheelSpinSettings s) =>
        new(s.SpinSeconds, s.SoundEnabled, s.Volume, s.AutoHide, s.AutoHideSeconds);

    private static WheelDto MapWheel(Wheel w) =>
        new(
            w.Id,
            w.Name,
            w.WinningMessage,
            w.RemoveWinners,
            (w.Properties ?? []).Select(p => new WheelSliceDto(p.Id, p.Label, p.Weight, p.Enabled, p.BackgroundColor, p.Won)).ToList());

    [GeneratedRegex("^#[0-9a-fA-F]{6}\\z")]
    private static partial Regex HexColorRegex();
}
