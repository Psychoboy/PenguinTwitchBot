using PenguinTwitchBot.Bot.Commands.Games;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record GameThemesResponseDto(
    bool DropGamesEnabled,
    List<DropGameTheme> Themes,
    Dictionary<string, string> SoundFallbacks);

public sealed record SaveGameThemesRequest(List<DropGameTheme> Themes);
