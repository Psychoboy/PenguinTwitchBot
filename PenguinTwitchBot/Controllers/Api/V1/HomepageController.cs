using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Bot.StreamSchedule;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/homepage")]
[Produces("application/json")]
public sealed class HomepageController(
    IHomepageLayoutService layoutService,
    ICounterService counterService,
    IDeathCounterService deathCounterService,
    ISchedule schedule,
    IStreamerToolsService streamerTools) : ControllerBase
{
    internal const int MaxWidgets = 50;
    internal const int MaxCountersPerWidget = 25;
    internal const int MaxTitleLength = 100;
    internal const int MaxSongLimit = 100;
    internal const int MaxMonths = 120;
    internal const int MaxMessageLength = 500;
    private const int ScheduleCount = 5;

    private static readonly Dictionary<string, StreamerQuickTool> QuickTools = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pause-alerts"] = StreamerQuickTool.PauseAlerts,
        ["resume-alerts"] = StreamerQuickTool.ResumeAlerts,
        ["reconnect"] = StreamerQuickTool.Reconnect,
        ["force-online"] = StreamerQuickTool.ForceOnline,
        ["force-offline"] = StreamerQuickTool.ForceOffline,
        ["update-events"] = StreamerQuickTool.UpdateEvents,
        ["update-schedule"] = StreamerQuickTool.UpdateSchedule,
        ["update-editors"] = StreamerQuickTool.UpdateEditors,
        ["cleanup-logs"] = StreamerQuickTool.CleanupLogs,
    };

    [HttpGet("layout")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(HomepageLayoutResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<HomepageLayoutResponseDto>> GetLayout()
    {
        var (layout, revision) = await layoutService.GetLayoutWithRevisionAsync();
        return Ok(ToResponse(layout, revision));
    }

    [HttpPut("layout")]
    [Authorize(Roles = "Streamer")]
    [ProducesResponseType(typeof(HomepageLayoutResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HomepageLayoutResponseDto>> SaveLayout([FromBody] UpdateHomepageLayoutRequest? request)
    {
        if (request?.Widgets is null)
        {
            return Problem(title: "Invalid layout", detail: "A widget list is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var error = ValidateWidgets(request.Widgets);
        if (error is not null)
        {
            return Problem(title: "Invalid layout", detail: error, statusCode: StatusCodes.Status400BadRequest);
        }

        var config = new HomepageLayoutConfig
        {
            Widgets = request.Widgets.Select(w => new HomepageWidgetConfig
            {
                Id = w.Id,
                Type = HomepageWidgetCatalog.TryGetDefinition(w.Type.Trim(), out var definition) ? definition.Type : w.Type,
                Title = w.Title,
                SongLimit = w.SongLimit,
                Months = w.Months,
                SubscriberMetricMode = w.SubscriberMetricMode,
                Counters = (w.Counters ?? []).Select(c => new HomepageCounterItemConfig
                {
                    CounterType = c.CounterType,
                    CounterName = c.CounterName,
                    CustomLabel = c.CustomLabel
                }).ToList()
            }).ToList()
        };

        if (!await layoutService.TrySaveLayoutAsync(config, request.ExpectedRevision))
        {
            return LayoutConflict();
        }

        return await GetLayout();
    }

    [HttpPost("layout/reset")]
    [Authorize(Roles = "Streamer")]
    [ProducesResponseType(typeof(HomepageLayoutResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HomepageLayoutResponseDto>> ResetLayout(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ResetHomepageLayoutRequest? request)
    {
        if (!await layoutService.TryResetLayoutAsync(request?.ExpectedRevision))
        {
            return LayoutConflict();
        }

        return await GetLayout();
    }

    [HttpGet("widgets/{id:guid}/counters")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(HomepageCountersResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HomepageCountersResponseDto>> GetWidgetCounters(Guid id)
    {
        var (layout, _) = await layoutService.GetLayoutWithRevisionAsync();
        var widget = layout.Widgets.FirstOrDefault(w =>
            w.Id == id && string.Equals(w.Type, HomepageWidgetCatalog.Counters, StringComparison.OrdinalIgnoreCase));
        if (widget is null)
        {
            return Problem(title: "Widget not found", detail: "No counters widget with that id is on the homepage.", statusCode: StatusCodes.Status404NotFound);
        }

        var (game, deathCount) = await deathCounterService.GetCurrentDeathCountAsync();
        var items = new List<HomepageCounterValueDto>();
        foreach (var config in widget.Counters)
        {
            if (string.Equals(config.CounterType, "death", StringComparison.OrdinalIgnoreCase))
            {
                items.Add(new HomepageCounterValueDto(
                    "death",
                    "death",
                    string.IsNullOrWhiteSpace(config.CustomLabel) ? "Deaths" : config.CustomLabel,
                    deathCount));
                continue;
            }

            if (string.IsNullOrWhiteSpace(config.CounterName))
            {
                continue;
            }

            var counter = await counterService.GetCounterByNameAsync(config.CounterName);
            var label = !string.IsNullOrWhiteSpace(config.CustomLabel)
                ? config.CustomLabel
                : !string.IsNullOrWhiteSpace(counter?.DisplayName) ? counter.DisplayName : config.CounterName;
            items.Add(new HomepageCounterValueDto("generic", config.CounterName, label, counter?.Amount ?? 0));
        }

        return Ok(new HomepageCountersResponseDto(items, game ?? string.Empty));
    }

    [HttpPost("counters/adjust")]
    [Authorize(Roles = "Streamer")]
    [ProducesResponseType(typeof(AdjustHomepageCounterResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdjustHomepageCounterResponseDto>> AdjustCounter([FromBody] AdjustHomepageCounterRequest? request)
    {
        if (request is null)
        {
            return Problem(title: "Invalid request", detail: "A request body is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        CounterOperation? operation = request.Operation?.Trim().ToLowerInvariant() switch
        {
            "increment" => CounterOperation.Increment,
            "decrement" => CounterOperation.Decrement,
            "reset" => CounterOperation.Reset,
            _ => null
        };
        if (operation is null)
        {
            return Problem(title: "Invalid operation", detail: "Operation must be increment, decrement, or reset.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.Equals(request.CounterType, "death", StringComparison.OrdinalIgnoreCase))
        {
            var (game, amount) = await deathCounterService.AdjustCurrentDeathCountAsync(operation.Value);
            return Ok(new AdjustHomepageCounterResponseDto(amount, game ?? string.Empty));
        }

        if (string.IsNullOrWhiteSpace(request.CounterName))
        {
            return Problem(title: "Invalid counter", detail: "A counter name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await counterService.AdjustCounterAsync(request.CounterName.Trim(), operation.Value);
        if (!result.Success)
        {
            return Problem(title: "Counter not updated", detail: result.ErrorMessage ?? "Failed to update counter.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new AdjustHomepageCounterResponseDto(result.NewValue, string.Empty));
    }

    [HttpGet("schedule")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<HomepageScheduledStreamDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<HomepageScheduledStreamDto>>> GetSchedule()
    {
        var streams = await schedule.GetNextStreams();
        return Ok(streams
            .Take(ScheduleCount)
            .Select(s => new HomepageScheduledStreamDto(s.Title, AsUtc(s.Start), AsUtc(s.End)))
            .ToList());
    }

    [HttpPost("tools/{tool}")]
    [Authorize(Roles = "Streamer")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunTool(string tool)
    {
        if (!QuickTools.TryGetValue(tool, out var quickTool))
        {
            return Problem(title: "Unknown tool", detail: "That streamer tool does not exist.", statusCode: StatusCodes.Status404NotFound);
        }

        await streamerTools.RunAsync(quickTool);
        return NoContent();
    }

    [HttpPost("send-message")]
    [Authorize(Roles = "Streamer")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendMessage([FromBody] HomepageSendMessageRequest? request)
    {
        var message = request?.Message?.Trim();
        if (string.IsNullOrWhiteSpace(message))
        {
            return Problem(title: "Message required", detail: "Enter a message to send.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (message.Length > MaxMessageLength)
        {
            return Problem(title: "Message too long", detail: $"Messages can be at most {MaxMessageLength} characters.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.Equals(request!.SendAs, "bot", StringComparison.OrdinalIgnoreCase))
        {
            await streamerTools.SendAsBotAsync(message, request.SourceOnly);
        }
        else if (string.Equals(request.SendAs, "streamer", StringComparison.OrdinalIgnoreCase))
        {
            await streamerTools.SendAsStreamerAsync(message);
        }
        else
        {
            return Problem(title: "Invalid sender", detail: "Send as must be streamer or bot.", statusCode: StatusCodes.Status400BadRequest);
        }

        return NoContent();
    }

    internal static string? ValidateWidgets(IReadOnlyList<HomepageWidgetDto> widgets)
    {
        if (widgets.Count > MaxWidgets)
        {
            return $"A homepage can have at most {MaxWidgets} widgets.";
        }

        var ids = new HashSet<Guid>();
        foreach (var widget in widgets)
        {
            if (widget is null)
            {
                return "Widgets cannot be empty.";
            }

            if (widget.Id != Guid.Empty && !ids.Add(widget.Id))
            {
                return "Each widget must have a unique id.";
            }

            if (string.IsNullOrWhiteSpace(widget.Type)
                || !HomepageWidgetCatalog.TryGetDefinition(widget.Type.Trim(), out var definition))
            {
                return $"Unknown widget type '{widget.Type}'.";
            }

            if (widget.Title?.Trim().Length > MaxTitleLength)
            {
                return $"{definition.DisplayName} title can be at most {MaxTitleLength} characters.";
            }

            if (widget.SongLimit is < 1 or > MaxSongLimit)
            {
                return $"Songs to Show must be between 1 and {MaxSongLimit}.";
            }

            if (widget.Months is < 0 or > MaxMonths)
            {
                return $"Months to Include must be between 0 and {MaxMonths}.";
            }

            var counters = widget.Counters ?? [];
            if (counters.Count > MaxCountersPerWidget)
            {
                return $"A counters widget can show at most {MaxCountersPerWidget} counters.";
            }

            if (counters.Any(c => c is null || c.CustomLabel?.Trim().Length > MaxTitleLength))
            {
                return $"Counter labels can be at most {MaxTitleLength} characters.";
            }
        }

        return null;
    }

    private ObjectResult LayoutConflict() => Problem(
        title: "Layout changed",
        detail: "The homepage layout was changed somewhere else. Reload it and try again.",
        statusCode: StatusCodes.Status409Conflict);

    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();

    private static HomepageLayoutResponseDto ToResponse(HomepageLayoutConfig layout, string revision) => new(
        layout.Widgets.Select(w => new HomepageWidgetDto(
            w.Id,
            w.Type,
            w.Title,
            w.SongLimit,
            w.Months,
            w.SubscriberMetricMode,
            w.Counters.Select(c => new HomepageCounterItemDto(c.CounterType, c.CounterName, c.CustomLabel)).ToList()))
            .ToList(),
        revision,
        HomepageWidgetCatalog.Definitions.Select(d => new HomepageWidgetDefinitionDto(
            d.Type,
            d.DisplayName,
            d.Description,
            d.SupportsTitle,
            d.SupportsSongLimit,
            d.SupportsMonths,
            d.StreamerOnly)).ToList());
}
