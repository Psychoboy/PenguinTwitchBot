using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Racing;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record RacingGameStateDto(
    bool DropGamesEnabled,
    string OverlayKey,
    IReadOnlyList<DropThemeSummaryDto> Themes,
    RacingGameSettings Settings,
    RacingMessageSettings DefaultMessages);
