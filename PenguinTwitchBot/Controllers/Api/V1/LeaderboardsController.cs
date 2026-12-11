using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Models;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/leaderboards")]
[Produces("application/json")]
public sealed class LeaderboardsController(
    LeaderboardsLayoutService layoutService,
    IPointsSystem pointsSystem,
    Leaderboards leaderboards,
    ISubscriptionTracker subscriptionTracker) : ControllerBase
{
    private const int MaxPageSize = 100;

    [HttpGet("layout")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LeaderboardsLayoutResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<LeaderboardsLayoutResponseDto>> GetLayout()
    {
        var pointTypes = (await pointsSystem.GetPointTypes()).ToList();
        var saved = await layoutService.GetLayoutAsync();
        var layout = LeaderboardsWidgetCatalog.Normalize(
            saved ?? LeaderboardsWidgetCatalog.CreateDefaultLayout(pointTypes.FirstOrDefault()?.Id));

        var widgets = layout.Widgets
            .Select(w => new LeaderboardWidgetDto(w.Id, w.Type, w.Title, w.PointTypeId))
            .ToList();

        var pointTypeDtos = pointTypes
            .Select(p => new LeaderboardPointTypeDto(p.Id, p.Name))
            .ToList();

        var catalog = LeaderboardsWidgetCatalog.Definitions
            .Select(d => new LeaderboardWidgetDefinitionDto(
                d.Type,
                d.DisplayName,
                d.Description,
                d.SupportsTitle,
                d.SupportsPointType))
            .ToList();

        return Ok(new LeaderboardsLayoutResponseDto(widgets, pointTypeDtos, catalog));
    }

    [HttpPut("layout")]
    [Authorize(Roles = "Streamer")]
    [ProducesResponseType(typeof(LeaderboardsLayoutResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<LeaderboardsLayoutResponseDto>> SaveLayout([FromBody] UpdateLeaderboardsLayoutRequest request)
    {
        var config = new LeaderboardsLayoutConfig
        {
            Widgets = (request.Widgets ?? [])
                .Select(w => LeaderboardsWidgetCatalog.Normalize(new LeaderboardWidgetConfig
                {
                    Id = w.Id,
                    Type = w.Type,
                    Title = w.Title ?? string.Empty,
                    PointTypeId = w.PointTypeId
                }))
                .ToList()
        };

        await layoutService.SaveLayoutAsync(config);
        return await GetLayout();
    }

    [HttpPost("layout/reset")]
    [Authorize(Roles = "Streamer")]
    [ProducesResponseType(typeof(LeaderboardsLayoutResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<LeaderboardsLayoutResponseDto>> ResetLayout()
    {
        await layoutService.ResetLayoutAsync();
        return await GetLayout();
    }

    [HttpGet("entries")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LeaderboardEntriesResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<LeaderboardEntriesResponseDto>> GetEntries(
        [FromQuery] string type,
        [FromQuery] Guid? pointTypeId = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            return Problem(
                title: "Invalid leaderboard type",
                detail: "A leaderboard widget type is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var filter = new PaginationFilter
        {
            Page = page - 1,
            Count = pageSize,
            Filter = search?.Trim() ?? string.Empty
        };

        if (string.Equals(type, LeaderboardsWidgetCatalog.PointLeaderboard, StringComparison.OrdinalIgnoreCase))
        {
            var resolvedPointTypeId = pointTypeId ?? (await pointsSystem.GetPointTypes()).FirstOrDefault()?.Id ?? Guid.Empty;
            if (resolvedPointTypeId == Guid.Empty)
            {
                return Ok(new LeaderboardEntriesResponseDto([], 0, page, pageSize));
            }

            var response = await pointsSystem.GetLeaderPositions(filter, resolvedPointTypeId);
            return Ok(ToResponse(response, isDuration: false, page, pageSize));
        }

        if (string.Equals(type, LeaderboardsWidgetCatalog.Loudest, StringComparison.OrdinalIgnoreCase))
        {
            var response = await leaderboards.GetLoudest(filter);
            return Ok(ToResponse(response, isDuration: false, page, pageSize));
        }

        if (string.Equals(type, LeaderboardsWidgetCatalog.WatchedTime, StringComparison.OrdinalIgnoreCase))
        {
            var response = await leaderboards.GetTime(filter);
            return Ok(ToResponse(response, isDuration: true, page, pageSize));
        }

        return Problem(
            title: "Unsupported leaderboard type",
            detail: $"Leaderboard type '{type}' is not supported.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpGet("subscribers")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SubscriberLeaderboardResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SubscriberLeaderboardResponseDto>> GetSubscribers(
        [FromQuery] string metric = "total",
        [FromQuery] int limit = 10)
    {
        var normalized = (metric ?? "total").Trim().ToLowerInvariant();
        var enumMetric = normalized == "consecutive"
            ? SubscriberLeaderboardMetric.ConsecutiveMonths
            : SubscriberLeaderboardMetric.TotalMonths;

        var entries = await subscriptionTracker.GetTopCurrentSubscribersAsync(enumMetric, Math.Clamp(limit, 1, 100));
        var items = entries
            .Select(e => new SubscriberLeaderboardEntryDto(
                Rank: e.Rank,
                DisplayName: e.DisplayName,
                Tier: e.Tier,
                TotalMonths: e.TotalMonths,
                ConsecutiveMonths: e.ConsecutiveMonths))
            .ToList();

        return Ok(new SubscriberLeaderboardResponseDto(items, normalized == "consecutive" ? "consecutive" : "total"));
    }

    private static LeaderboardEntriesResponseDto ToResponse(
        PagedDataResponse<LeaderPosition> response,
        bool isDuration,
        int page,
        int pageSize)
    {
        var items = response.Data
            .Select(x => new LeaderboardEntryDto(
                Rank: x.Rank,
                Name: x.Name,
                Amount: x.Amount,
                DisplayAmount: isDuration
                    ? StaticTools.ConvertToCompoundDuration(x.Amount)
                    : x.Amount.ToString("n0")))
            .ToList();

        return new LeaderboardEntriesResponseDto(items, response.TotalItems, page, pageSize);
    }
}
