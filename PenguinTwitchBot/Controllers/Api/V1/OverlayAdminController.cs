using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.Overlay.Credits;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Database.Bot.Models.Overlay;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record OverlayLayoutListItemDto(
    Guid Id,
    string Name,
    bool IsDefault,
    int CanvasWidth,
    int CanvasHeight,
    int WidgetCount);

public sealed record OverlayWidgetEditorDto(
    Guid Id,
    string WidgetType,
    bool IsEnabled,
    int X,
    int Y,
    int Width,
    int Height,
    int ZIndex,
    string? CustomSettings,
    bool IsLocked = false);

public sealed record OverlayLayoutDetailDto(
    Guid Id,
    string Name,
    bool IsDefault,
    int CanvasWidth,
    int CanvasHeight,
    IReadOnlyList<OverlayWidgetEditorDto> Widgets);

public sealed record OverlayWidgetTypeDto(
    string Type,
    string DisplayName,
    string SourcePath,
    int DefaultWidth,
    int DefaultHeight);

public sealed record OverlayEditorBootstrapDto(
    string OverlayKey,
    int GlobalFireworksCap,
    IReadOnlyList<OverlayLayoutListItemDto> Layouts,
    IReadOnlyList<OverlayWidgetTypeDto> WidgetTypes,
    IReadOnlyList<string> TimerNames,
    IReadOnlyList<string> CounterNames,
    IReadOnlyList<string> CreditsProfileNames);

public sealed record CreateOverlayLayoutRequest(string Name, int CanvasWidth = 1920, int CanvasHeight = 1080);

public sealed record SaveOverlayWidgetDto(
    Guid? Id,
    string WidgetType,
    bool IsEnabled,
    int X,
    int Y,
    int Width,
    int Height,
    int ZIndex,
    string? CustomSettings,
    bool IsLocked = false);

public sealed record SaveOverlayLayoutRequest(
    string Name,
    int CanvasWidth,
    int CanvasHeight,
    List<SaveOverlayWidgetDto> Widgets);

public sealed record RegenerateOverlayKeyResponse(string OverlayKey);

[ApiController]
[Route("api/v1/overlay/editor")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class OverlayAdminController(
    IServiceScopeFactory scopeFactory,
    IOverlaySecurityService overlaySecurityService,
    IStreamTimerService streamTimerService,
    ICounterService counterService,
    ICreditsService creditsService,
    IWebSocketMessenger webSocketMessenger) : ControllerBase
{
    [HttpGet("bootstrap")]
    [ProducesResponseType(typeof(OverlayEditorBootstrapDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OverlayEditorBootstrapDto>> GetBootstrap(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var layouts = await uow.OverlayLayouts.GetAllWithWidgetsAsync();
        var key = await overlaySecurityService.GetOverlayKeyAsync();
        var globalCap = await FireworksQueueDefaults.GetGlobalMaxQueuedBurstsAsync(uow);
        var timers = streamTimerService.GetTimerNames().ToList();
        var counters = (await counterService.GetAllCountersAsync()).Select(c => c.CounterName).OrderBy(n => n).ToList();
        var creditsProfiles = (await creditsService.GetProfileNamesAsync(cancellationToken)).ToList();

        return Ok(new OverlayEditorBootstrapDto(
            key,
            globalCap,
            layouts.Select(l => new OverlayLayoutListItemDto(
                l.Id,
                l.Name,
                l.IsDefault,
                l.CanvasWidth,
                l.CanvasHeight,
                l.Widgets.Count)).ToList(),
            WidgetRegistry.All.Select(w => new OverlayWidgetTypeDto(
                w.Type,
                w.DisplayName,
                w.SourcePath,
                w.DefaultWidth,
                w.DefaultHeight)).ToList(),
            timers,
            counters,
            creditsProfiles));
    }

    [HttpGet("layouts/{id:guid}")]
    [ProducesResponseType(typeof(OverlayLayoutDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OverlayLayoutDetailDto>> GetLayout(Guid id)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var layout = await uow.OverlayLayouts.GetByIdWithWidgetsAsync(id);
        if (layout == null)
        {
            return Problem(title: "Not found", detail: "Overlay layout not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(MapLayout(layout));
    }

    [HttpPost("layouts")]
    [ProducesResponseType(typeof(OverlayLayoutDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<OverlayLayoutDetailDto>> CreateLayout([FromBody] CreateOverlayLayoutRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Layout name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var existing = await uow.OverlayLayouts.GetAllWithWidgetsAsync();
        var layout = new OverlayLayout
        {
            Name = request.Name.Trim(),
            IsDefault = existing.Count == 0,
            CanvasWidth = Math.Clamp(request.CanvasWidth, 320, 7680),
            CanvasHeight = Math.Clamp(request.CanvasHeight, 240, 4320),
        };
        await uow.OverlayLayouts.AddAsync(layout);
        await uow.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, MapLayout(layout));
    }

    [HttpPut("layouts/{id:guid}")]
    [ProducesResponseType(typeof(OverlayLayoutDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OverlayLayoutDetailDto>> SaveLayout(Guid id, [FromBody] SaveOverlayLayoutRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Layout name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var layout = await uow.OverlayLayouts.GetByIdWithWidgetsAsync(id);
        if (layout == null)
        {
            return Problem(title: "Not found", detail: "Overlay layout not found.", statusCode: StatusCodes.Status404NotFound);
        }

        layout.Name = request.Name.Trim();
        layout.CanvasWidth = Math.Clamp(request.CanvasWidth, 320, 7680);
        layout.CanvasHeight = Math.Clamp(request.CanvasHeight, 240, 4320);
        uow.OverlayLayouts.Update(layout);

        var existing = layout.Widgets.ToList();
        var existingById = existing.ToDictionary(w => w.Id);
        var incoming = request.Widgets ?? [];
        var retainedIds = incoming
            .Where(w => w.Id.HasValue && w.Id.Value != Guid.Empty && existingById.ContainsKey(w.Id.Value))
            .Select(w => w.Id!.Value)
            .ToHashSet();

        foreach (var removed in existing.Where(w => !retainedIds.Contains(w.Id)))
        {
            uow.OverlayWidgets.Remove(removed);
        }

        foreach (var w in incoming)
        {
            OverlayWidget entity;
            if (w.Id is { } wid && wid != Guid.Empty && existingById.TryGetValue(wid, out var found))
            {
                entity = found;
            }
            else
            {
                entity = new OverlayWidget { Id = Guid.CreateVersion7(), OverlayLayoutId = id };
                uow.OverlayWidgets.Add(entity);
            }

            entity.WidgetType = w.WidgetType;
            entity.IsEnabled = w.IsEnabled;
            entity.IsLocked = w.IsLocked;
            entity.X = w.X;
            entity.Y = w.Y;
            entity.Width = Math.Max(20, w.Width);
            entity.Height = Math.Max(20, w.Height);
            entity.ZIndex = w.ZIndex;
            entity.CustomSettings = w.CustomSettings;
        }

        await uow.SaveChangesAsync();
        await webSocketMessenger.AddToQueue(WsTopics.Overlay, JsonSerializer.Serialize(new { type = "overlay_reload" }));

        var reloaded = await uow.OverlayLayouts.GetByIdWithWidgetsAsync(id);
        return Ok(MapLayout(reloaded!));
    }

    [HttpPost("layouts/{id:guid}/duplicate")]
    [ProducesResponseType(typeof(OverlayLayoutDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<OverlayLayoutDetailDto>> DuplicateLayout(Guid id)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var source = await uow.OverlayLayouts.GetByIdWithWidgetsAsync(id);
        if (source == null)
        {
            return Problem(title: "Not found", detail: "Overlay layout not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var existingNames = (await uow.OverlayLayouts.GetAllWithWidgetsAsync())
            .Select(l => l.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var candidateName = $"{source.Name} (Copy)";
        var suffix = 2;
        while (existingNames.Contains(candidateName))
        {
            candidateName = $"{source.Name} (Copy {suffix})";
            suffix += 1;
        }

        var copy = new OverlayLayout
        {
            Name = candidateName,
            IsDefault = false,
            CanvasWidth = source.CanvasWidth,
            CanvasHeight = source.CanvasHeight,
            Widgets = source.Widgets.Select(w => new OverlayWidget
            {
                Id = Guid.CreateVersion7(),
                WidgetType = w.WidgetType,
                IsEnabled = w.IsEnabled,
                IsLocked = w.IsLocked,
                X = w.X,
                Y = w.Y,
                Width = w.Width,
                Height = w.Height,
                ZIndex = w.ZIndex,
                CustomSettings = w.CustomSettings,
            }).ToList()
        };

        await uow.OverlayLayouts.AddAsync(copy);
        await uow.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, MapLayout(copy));
    }

    [HttpPost("layouts/{id:guid}/set-default")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetDefault(Guid id)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var all = await uow.OverlayLayouts.GetAllWithWidgetsAsync();
        if (!all.Any(l => l.Id == id))
        {
            return Problem(title: "Not found", detail: "Overlay layout not found.", statusCode: StatusCodes.Status404NotFound);
        }

        foreach (var l in all)
        {
            l.IsDefault = l.Id == id;
            uow.OverlayLayouts.Update(l);
        }
        await uow.SaveChangesAsync();
        await webSocketMessenger.AddToQueue(WsTopics.Overlay, JsonSerializer.Serialize(new { type = "overlay_reload" }));
        return NoContent();
    }

    [HttpDelete("layouts/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteLayout(Guid id)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var layout = await uow.OverlayLayouts.GetByIdWithWidgetsAsync(id);
        if (layout == null)
        {
            return Problem(title: "Not found", detail: "Overlay layout not found.", statusCode: StatusCodes.Status404NotFound);
        }

        uow.OverlayLayouts.Remove(layout);
        await uow.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("key/regenerate")]
    [ProducesResponseType(typeof(RegenerateOverlayKeyResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<RegenerateOverlayKeyResponse>> RegenerateKey()
    {
        var key = await overlaySecurityService.RegenerateOverlayKeyAsync();
        return Ok(new RegenerateOverlayKeyResponse(key));
    }

    [HttpPost("fireworks/{widgetId:guid}/test")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> TestFireworks(Guid widgetId)
    {
        await webSocketMessenger.AddToQueue(new WsEvent
        {
            Event = new WsEventType { Source = "Overlay", Type = "Fireworks" },
            Data = new Dictionary<string, object>
            {
                ["widgetId"] = widgetId.ToString("D"),
                ["count"] = 3,
                ["duration"] = 3,
            }
        });
        return NoContent();
    }

    private static OverlayLayoutDetailDto MapLayout(OverlayLayout l) =>
        new(
            l.Id,
            l.Name,
            l.IsDefault,
            l.CanvasWidth,
            l.CanvasHeight,
            (l.Widgets ?? [])
                .OrderBy(w => w.ZIndex)
                .Select(w => new OverlayWidgetEditorDto(
                    w.Id,
                    w.WidgetType,
                    w.IsEnabled,
                    w.X,
                    w.Y,
                    w.Width,
                    w.Height,
                    w.ZIndex,
                    w.CustomSettings,
                    w.IsLocked))
                .ToList());
}
