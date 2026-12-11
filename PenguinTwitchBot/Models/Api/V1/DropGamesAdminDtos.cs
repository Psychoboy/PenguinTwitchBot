namespace PenguinTwitchBot.Models.Api.V1;

public sealed record DropThemeSummaryDto(string Id, string Name, bool IsStock);

public sealed record DropGameStateDto<TSettings>(
    bool DropGamesEnabled,
    string OverlayKey,
    IReadOnlyList<DropThemeSummaryDto> Themes,
    TSettings Settings);

public sealed record DropGameTestActionRequest(
    string Action,
    string? Username = null,
    string? EmoteOrImage = null,
    string? Size = null,
    string? Speed = null,
    string? Pattern = null,
    int? Count = null,
    int? Power = null,
    int? RacerCount = null,
    bool? AutoLaunch = null);

public sealed record DropGameTestActionResponse(
    string Message,
    string Severity = "info");
