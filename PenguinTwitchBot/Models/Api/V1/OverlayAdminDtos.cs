namespace PenguinTwitchBot.Models.Api.V1;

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
