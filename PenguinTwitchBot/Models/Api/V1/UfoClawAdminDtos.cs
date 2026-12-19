using PenguinTwitchBot.Bot.Commands.Games.UfoClaw;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record UfoClawCompletedGrabDto(
    string WinnerLabel,
    string PrizeSetName,
    string Mode);

public sealed record UfoClawViewerRowDto(
    string Id,
    string Label,
    bool AlreadySelected);

public sealed record UfoClawStateDto(
    bool DropGamesEnabled,
    string OverlayKey,
    bool Busy,
    int EligibleCount,
    string Mode,
    string PrizeSetId,
    bool Visible,
    bool EntriesOpen,
    UfoClawSettings Settings,
    UfoClawMessageSettings DefaultMessages,
    IReadOnlyList<UfoClawViewerRowDto> Viewers,
    UfoClawCompletedGrabDto? CompletedGrab);

public sealed record UfoClawControlRequest(
    string Operation,
    string? Mode = "prizes",
    string? PrizeSetId = "");

public sealed record UfoClawWidgetSettingsPatchRequest(
    bool SoundEnabled,
    double Volume,
    bool Tease,
    int SlipChancePercent,
    int MaxSuspenseDrops,
    bool AutoHide,
    bool PitBackgroundEnabled,
    int LeftSafeGapPixels,
    int RightSafeGapPixels);
