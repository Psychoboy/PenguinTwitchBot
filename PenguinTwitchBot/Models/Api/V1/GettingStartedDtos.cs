namespace PenguinTwitchBot.Models.Api.V1;

public sealed record GettingStartedDto(
    bool StreamerConnected,
    bool BotTested,
    bool BotIsModerator,
    bool HasAction,
    bool OverlayConnected,
    bool HasIntegration,
    string? OverlayLayoutName,
    string? OverlayKey,
    string? BotUsername,
    string? BroadcasterName,
    bool Completed,
    bool Dismissed);

public sealed record SetGettingStartedDismissedRequest(bool Dismissed);
