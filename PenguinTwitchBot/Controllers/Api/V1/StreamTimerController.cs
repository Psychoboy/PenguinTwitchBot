using PenguinTwitchBot.Models.Api.V1;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Overlay;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/overlay/timers")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class StreamTimerController(IStreamTimerService timerService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(StreamTimersStateDto), StatusCodes.Status200OK)]
    public ActionResult<StreamTimersStateDto> GetState([FromQuery] string? name = null)
    {
        var names = timerService.GetTimerNames().ToList();
        var selectedName = !string.IsNullOrWhiteSpace(name) && names.Contains(name, StringComparer.OrdinalIgnoreCase)
            ? names.First(n => n.Equals(name, StringComparison.OrdinalIgnoreCase))
            : names.FirstOrDefault() ?? "Default";

        return Ok(new StreamTimersStateDto(names, MapTimer(selectedName)));
    }

    [HttpPost]
    [ProducesResponseType(typeof(StreamTimersStateDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<StreamTimersStateDto>> Create([FromBody] CreateStreamTimerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Invalid name", detail: "Timer name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var trimmed = request.Name.Trim();
        var created = await timerService.CreateTimerAsync(trimmed);
        if (!created)
        {
            return Problem(title: "Duplicate timer", detail: $"A timer named '{trimmed}' already exists.", statusCode: StatusCodes.Status409Conflict);
        }

        var names = timerService.GetTimerNames().ToList();
        return StatusCode(StatusCodes.Status201Created, new StreamTimersStateDto(names, MapTimer(trimmed)));
    }

    [HttpDelete("{name}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(string name)
    {
        if (string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase))
        {
            return Problem(title: "Cannot delete default", detail: "The 'Default' timer cannot be deleted.", statusCode: StatusCodes.Status400BadRequest);
        }

        var deleted = await timerService.DeleteTimerAsync(name);
        if (!deleted)
        {
            return Problem(title: "Not found", detail: $"Timer '{name}' was not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return NoContent();
    }

    [HttpPut("{name}/configure")]
    [ProducesResponseType(typeof(StreamTimerItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StreamTimerItemDto>> Configure(string name, [FromBody] ConfigureStreamTimerRequest request)
    {
        if (!TimerDuration.TryParse(request.StartingTime, out var seconds))
        {
            return Problem(title: "Invalid time", detail: "Enter a positive number of seconds or an hh:mm:ss starting time.", statusCode: StatusCodes.Status400BadRequest);
        }

        var direction = string.Equals(request.Direction, "down", StringComparison.OrdinalIgnoreCase) ? "down" : "up";
        await timerService.ConfigureTimerAsync(name, direction, seconds);
        return Ok(MapTimer(name));
    }

    [HttpPost("{name}/start")]
    [ProducesResponseType(typeof(StreamTimerItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StreamTimerItemDto>> Start(string name, [FromBody] StartStreamTimerRequest request)
    {
        var direction = string.Equals(request.Direction, "down", StringComparison.OrdinalIgnoreCase) ? "down" : "up";
        await timerService.StartTimerAsync(name, direction);
        return Ok(MapTimer(name));
    }

    [HttpPost("{name}/count-down-to")]
    [ProducesResponseType(typeof(StreamTimerItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StreamTimerItemDto>> CountDownTo(string name, [FromBody] CountDownToRequest request)
    {
        if (request.Target <= DateTimeOffset.UtcNow)
        {
            return Problem(title: "Invalid time", detail: "Choose a date and time in the future.", statusCode: StatusCodes.Status400BadRequest);
        }

        await timerService.CountDownToAsync(name, request.Target.UtcDateTime);
        return Ok(MapTimer(name));
    }

    [HttpPost("{name}/stop")]
    [ProducesResponseType(typeof(StreamTimerItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StreamTimerItemDto>> Stop(string name)
    {
        await timerService.StopTimerAsync(name);
        return Ok(MapTimer(name));
    }

    [HttpPost("{name}/reset")]
    [ProducesResponseType(typeof(StreamTimerItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StreamTimerItemDto>> Reset(string name)
    {
        await timerService.StopTimerAsync(name, reset: true);
        return Ok(MapTimer(name));
    }

    [HttpPost("{name}/add")]
    [ProducesResponseType(typeof(StreamTimerItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StreamTimerItemDto>> AddTime(string name, [FromBody] AdjustStreamTimerRequest request)
    {
        if (!TryResolveSeconds(request, out var seconds))
        {
            return Problem(title: "Invalid amount", detail: "Enter a positive number of seconds or an hh:mm:ss value.", statusCode: StatusCodes.Status400BadRequest);
        }

        await timerService.AddTimeAsync(name, seconds);
        return Ok(MapTimer(name));
    }

    [HttpPost("{name}/remove")]
    [ProducesResponseType(typeof(StreamTimerItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StreamTimerItemDto>> RemoveTime(string name, [FromBody] AdjustStreamTimerRequest request)
    {
        if (!TryResolveSeconds(request, out var seconds))
        {
            return Problem(title: "Invalid amount", detail: "Enter a positive number of seconds or an hh:mm:ss value.", statusCode: StatusCodes.Status400BadRequest);
        }

        await timerService.RemoveTimeAsync(name, seconds);
        return Ok(MapTimer(name));
    }

    [HttpPost("{name}/set")]
    [ProducesResponseType(typeof(StreamTimerItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StreamTimerItemDto>> SetTime(string name, [FromBody] AdjustStreamTimerRequest request)
    {
        if (!TryResolveSeconds(request, out var seconds))
        {
            return Problem(title: "Invalid amount", detail: "Enter a positive number of seconds or an hh:mm:ss value.", statusCode: StatusCodes.Status400BadRequest);
        }

        await timerService.SetTimeAsync(name, seconds);
        return Ok(MapTimer(name));
    }

    private static bool TryResolveSeconds(AdjustStreamTimerRequest request, out double seconds)
    {
        if (request.Seconds.HasValue)
        {
            if (!double.IsFinite(request.Seconds.Value))
            {
                seconds = 0;
                return false;
            }
            return TimerDuration.TryParse(
                request.Seconds.Value.ToString("R", CultureInfo.InvariantCulture),
                out seconds);
        }

        return TimerDuration.TryParse(request.Amount ?? string.Empty, out seconds);
    }

    private StreamTimerItemDto MapTimer(string name)
    {
        var state = timerService.GetState(name);
        var currentSeconds = timerService.GetCurrentSeconds(name);
        return new StreamTimerItemDto(
            name,
            state.IsRunning,
            state.Direction,
            currentSeconds,
            TimerDuration.Format(currentSeconds),
            state.TargetUtc);
    }
}
