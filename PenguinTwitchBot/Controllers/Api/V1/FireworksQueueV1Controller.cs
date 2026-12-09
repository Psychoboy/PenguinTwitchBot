using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record FireworksQueueJobDto(string JobId, int PendingBursts);

public sealed record FireworksQueueRowDto(
    Guid WidgetId,
    string LayoutName,
    bool IsEnabled,
    bool IsConnected,
    int PendingBursts,
    int MaxQueuedBursts,
    int MinLaunchGapMs,
    int RejectedBurstCount,
    IReadOnlyList<FireworksQueueJobDto> Jobs);

public sealed record FireworksQueueStateDto(
    int GlobalMaxQueuedBursts,
    string StandaloneUrl,
    IReadOnlyList<FireworksQueueRowDto> Queues);

public sealed record UpdateFireworksGlobalCapRequest(int GlobalMaxQueuedBursts);

[ApiController]
[Route("api/v1/overlay/fireworks-queue")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FireworksQueueV1Controller(
    IServiceScopeFactory scopeFactory,
    IFireworksQueueStatusStore queueStatusStore,
    IWebSocketMessenger webSocketMessenger,
    IOverlaySecurityService overlaySecurityService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(FireworksQueueStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FireworksQueueStateDto>> GetState()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var globalCap = await FireworksQueueDefaults.GetGlobalMaxQueuedBurstsAsync(unitOfWork);
        var overlayKey = await overlaySecurityService.GetOverlayKeyAsync();
        var standaloneUrl = $"/fireworks.html?key={Uri.EscapeDataString(overlayKey)}&defaultMaxQueuedBursts={globalCap}";

        var layouts = await unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync();
        var now = DateTime.UtcNow;

        var rows = layouts
            .SelectMany(layout => layout.Widgets
                .Where(widget => widget.Id != Guid.Empty && widget.WidgetType.Equals("fireworks", StringComparison.OrdinalIgnoreCase))
                .Select(widget =>
                {
                    var status = queueStatusStore.Get(widget.Id);
                    var isConnected = status != null && now - status.UpdatedAtUtc <= FireworksQueueDefaults.ConnectedWindow;
                    return new FireworksQueueRowDto(
                        widget.Id,
                        layout.Name,
                        widget.IsEnabled,
                        isConnected,
                        status?.PendingBursts ?? 0,
                        status?.MaxQueuedBursts ?? FireworksQueueDefaults.GetMaxQueuedBursts(widget.CustomSettings, globalCap),
                        status?.MinLaunchGapMs ?? FireworksQueueDefaults.GetMinLaunchGapMs(widget.CustomSettings),
                        status?.RejectedBurstCount ?? 0,
                        (status?.Jobs ?? []).Select(j => new FireworksQueueJobDto(j.JobId, j.PendingBursts)).ToList());
                }))
            .OrderBy(q => q.LayoutName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var configuredIds = rows.Select(q => q.WidgetId).ToHashSet();
        var standaloneRows = queueStatusStore.GetAll()
            .Where(s => s.IsStandalone && !configuredIds.Contains(s.WidgetId) && now - s.UpdatedAtUtc <= FireworksQueueDefaults.ConnectedWindow)
            .Select(s => new FireworksQueueRowDto(
                s.WidgetId,
                "Standalone / transient Fireworks source",
                true,
                true,
                s.PendingBursts,
                s.MaxQueuedBursts,
                s.MinLaunchGapMs,
                s.RejectedBurstCount,
                s.Jobs.Select(j => new FireworksQueueJobDto(j.JobId, j.PendingBursts)).ToList()))
            .ToList();

        rows.AddRange(standaloneRows);
        return Ok(new FireworksQueueStateDto(globalCap, standaloneUrl, rows));
    }

    [HttpPut("global-cap")]
    [ProducesResponseType(typeof(FireworksQueueStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FireworksQueueStateDto>> SetGlobalCap([FromBody] UpdateFireworksGlobalCapRequest request)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clamped = Math.Clamp(request.GlobalMaxQueuedBursts, 1, 2000);
        await FireworksQueueDefaults.SetGlobalMaxQueuedBurstsAsync(unitOfWork, clamped);
        await webSocketMessenger.AddToQueue(WsTopics.Overlay, JsonSerializer.Serialize(new { type = "overlay_reload" }));
        return await GetState();
    }

    [HttpPost("clear-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ClearAll()
    {
        await SendControlAsync("FireworksClearQueue", new Dictionary<string, object>());
        return NoContent();
    }

    [HttpPost("widgets/{widgetId:guid}/clear")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ClearWidget(Guid widgetId)
    {
        await SendControlAsync("FireworksClearQueue", new Dictionary<string, object>
        {
            ["widgetId"] = widgetId.ToString("D")
        });
        return NoContent();
    }

    [HttpPost("widgets/{widgetId:guid}/jobs/{jobId}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelJob(Guid widgetId, string jobId)
    {
        await SendControlAsync("FireworksCancelJob", new Dictionary<string, object>
        {
            ["widgetId"] = widgetId.ToString("D"),
            ["jobId"] = jobId
        });
        return NoContent();
    }

    private Task SendControlAsync(string type, Dictionary<string, object> data) =>
        webSocketMessenger.AddToQueue(new WsEvent
        {
            Event = new WsEventType { Source = "Overlay", Type = type },
            Data = data
        });
}
