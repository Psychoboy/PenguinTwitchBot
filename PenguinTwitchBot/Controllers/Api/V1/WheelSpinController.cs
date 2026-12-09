using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.WheelSpin;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Database.Bot.Models.Wheel;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record WheelSliceDto(Guid Id, string Label, float Weight);

public sealed record WheelDto(
    Guid Id,
    string Name,
    string WinningMessage,
    IReadOnlyList<WheelSliceDto> Properties);

public sealed record WheelsStateDto(
    bool FeatureEnabled,
    string OverlayUrl,
    IReadOnlyList<WheelDto> Wheels);

public sealed record SaveWheelSliceRequest(Guid? Id, string Label, float Weight);

public sealed record SaveWheelRequest(
    string Name,
    string WinningMessage,
    List<SaveWheelSliceRequest> Properties);

[ApiController]
[Route("api/v1/wheels")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class WheelSpinController(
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
            wheels.Select(MapWheel).ToList()));
    }

    [HttpPost]
    [ProducesResponseType(typeof(WheelDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<WheelDto>> Create([FromBody] SaveWheelRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.WinningMessage))
        {
            return Problem(title: "Invalid wheel", detail: "Wheel name and winning message are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var wheel = new Wheel
        {
            Name = request.Name.Trim(),
            WinningMessage = request.WinningMessage.Trim(),
            Properties = (request.Properties ?? [])
                .Where(p => !string.IsNullOrWhiteSpace(p.Label))
                .Select(p => new WheelProperty
                {
                    Label = p.Label.Trim(),
                    Weight = Math.Max(0.1f, p.Weight)
                })
                .ToList()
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

        var wheels = await wheelService.GetWheels();
        var existing = wheels.FirstOrDefault(w => w.Id == id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Wheel not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var incoming = (request.Properties ?? []).Where(p => !string.IsNullOrWhiteSpace(p.Label)).ToList();
        var retainedIds = incoming.Where(p => p.Id.HasValue && p.Id.Value != Guid.Empty).Select(p => p.Id!.Value).ToHashSet();
        var toDelete = existing.Properties.Where(p => !retainedIds.Contains(p.Id)).ToList();

        existing.Name = request.Name.Trim();
        existing.WinningMessage = request.WinningMessage.Trim();
        existing.Properties = incoming.Select(p =>
        {
            var match = p.Id.HasValue ? existing.Properties.FirstOrDefault(ep => ep.Id == p.Id.Value) : null;
            if (match != null)
            {
                match.Label = p.Label.Trim();
                match.Weight = Math.Max(0.1f, p.Weight);
                return match;
            }
            return new WheelProperty
            {
                Label = p.Label.Trim(),
                Weight = Math.Max(0.1f, p.Weight)
            };
        }).ToList();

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

        wheelService.ShowWheel(wheel);
        return NoContent();
    }

    [HttpPost("show-preview")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult ShowPreview([FromBody] SaveWheelRequest request)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        var wheel = new Wheel
        {
            Name = request.Name?.Trim() ?? string.Empty,
            WinningMessage = request.WinningMessage?.Trim() ?? string.Empty,
            Properties = (request.Properties ?? [])
                .Where(p => !string.IsNullOrWhiteSpace(p.Label))
                .Select((p, index) => new WheelProperty { Label = p.Label.Trim(), Weight = Math.Max(0.1f, p.Weight), Order = index + 1 })
                .ToList()
        };

        wheelService.ShowWheel(wheel);
        return NoContent();
    }

    [HttpPost("spin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Spin()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        wheelService.SpinWheel();
        return NoContent();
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
    public IActionResult ShowViewerWheel()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        wheelService.ShowNameWheel();
        return NoContent();
    }

    [HttpPost("viewer/spin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult SpinViewerWheel()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.WheeledGame))
        {
            return Problem(title: "Feature disabled", detail: "Wheel Spin feature is disabled.", statusCode: StatusCodes.Status409Conflict);
        }

        wheelService.SpinNameWheel();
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

    private static WheelDto MapWheel(Wheel w) =>
        new(
            w.Id,
            w.Name,
            w.WinningMessage,
            (w.Properties ?? []).Select(p => new WheelSliceDto(p.Id, p.Label, p.Weight)).ToList());
}
