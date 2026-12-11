namespace PenguinTwitchBot.Models.Api.V1;

public sealed record BotAuthStatusDto(
    string? BroadcasterName,
    string? BroadcasterUserId,
    bool StreamerConnected,
    string StreamerStatus,
    string? BotUsername,
    bool BotTokenValid,
    string? ClientId,
    bool HasClientSecret,
    bool HasExtensionSecret);

/// <summary>A null secret keeps the stored value; an empty extension secret clears it.</summary>
public sealed record SaveTwitchAppConfigRequest(
    string? BroadcasterName,
    string? BotUsername,
    string? ClientId,
    string? ClientSecret,
    string? ExtensionSecret);

public sealed record BotAuthActionResultDto(bool Success, string Message, BotAuthStatusDto Status);
