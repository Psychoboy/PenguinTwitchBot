using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Analytics;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/analytics")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class AnalyticsController(
    IUsageAnalyticsQueryService queryService,
    IUsageAnalyticsSettingsService settingsService) : ControllerBase
{
    public const int DefaultDays = 30;
    public const int DefaultTop = 25;
    public const int MaxTop = 200;

    [HttpGet("summary/{area}")]
    [ProducesResponseType(typeof(AnalyticsSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AnalyticsSummaryDto>> GetSummary(string area, [FromQuery] int? days, [FromQuery] int? top, CancellationToken ct)
    {
        if (!Enum.TryParse<UsageArea>(area, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
        {
            return Problem(title: "Invalid area", detail: "Unknown analytics area.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(await queryService.GetSummaryAsync(parsed, days ?? DefaultDays, Math.Clamp(top ?? DefaultTop, 1, MaxTop), ct));
    }

    [HttpGet("viewer/{userId}")]
    [ProducesResponseType(typeof(AnalyticsViewerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AnalyticsViewerDto>> GetViewer(string userId, [FromQuery] int? days, [FromQuery] int? top, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId) || userId.Trim().Length > 64)
        {
            return Problem(title: "Invalid viewer", detail: "A viewer user ID of up to 64 characters is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(await queryService.GetViewerAsync(userId, days ?? DefaultDays, Math.Clamp(top ?? DefaultTop, 1, MaxTop), ct));
    }

    [HttpGet("settings")]
    [ProducesResponseType(typeof(AnalyticsSettingsDto), StatusCodes.Status200OK)]
    public ActionResult<AnalyticsSettingsDto> GetSettings() => Ok(Map(settingsService.Current));

    [HttpPut("settings")]
    [ProducesResponseType(typeof(AnalyticsSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AnalyticsSettingsDto>> SaveSettings([FromBody] SaveAnalyticsSettingsRequest? request)
    {
        if (request is null)
        {
            return Problem(title: "Invalid request", detail: "A settings payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.RetentionDays is < 1 or > UsageAnalyticsSettings.MaxRetentionDays)
        {
            return Problem(title: "Invalid retention", detail: $"Retention must be between 1 and {UsageAnalyticsSettings.MaxRetentionDays} days.", statusCode: StatusCodes.Status400BadRequest);
        }

        var saved = await settingsService.SaveAsync(new UsageAnalyticsSettings(
            request.Commands,
            request.Emotes,
            request.Games,
            request.Actions,
            request.Fishing,
            request.PageViews,
            request.RetentionDays ?? settingsService.Current.RetentionDays));
        return Ok(Map(saved));
    }

    private static AnalyticsSettingsDto Map(UsageAnalyticsSettings s) =>
        new(s.Commands, s.Emotes, s.Games, s.Actions, s.Fishing, s.PageViews, s.RetentionDays);
}

[ApiController]
[Route("api/v1/analytics")]
[AllowAnonymous]
public sealed partial class PageViewAnalyticsController(IUsageTracker tracker) : ControllerBase
{
    public const int MaxDistinctRoutesPerDay = 500;

    private static readonly Lock RoutesLock = new();
    private static readonly HashSet<string> RoutesToday = new(StringComparer.Ordinal);
    private static DateTime _routesDay;

    [HttpPost("page-view")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public IActionResult RecordPageView([FromBody] RecordPageViewRequest? request)
    {
        var route = request?.Route?.Trim();
        if (string.IsNullOrEmpty(route) || !RoutePattern().IsMatch(route))
        {
            return Problem(title: "Invalid route", detail: "A route pattern such as /admin/fishing is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (AllowRoute(route, tracker.Today()))
        {
            tracker.Record(UsageCategories.PageView, route);
        }
        return NoContent();
    }

    internal static bool AllowRoute(string route, DateTime today)
    {
        lock (RoutesLock)
        {
            if (_routesDay != today)
            {
                _routesDay = today;
                RoutesToday.Clear();
            }

            if (RoutesToday.Contains(route)) return true;
            if (RoutesToday.Count >= MaxDistinctRoutesPerDay) return false;
            RoutesToday.Add(route);
            return true;
        }
    }

    [GeneratedRegex("^/[A-Za-z0-9/:_-]{0,119}$")]
    private static partial Regex RoutePattern();
}
