namespace PenguinTwitchBot.Models.Api.V1;

public sealed record WebSessionDto(
    string SessionId,
    string Username,
    string UserId,
    string LastPage,
    DateTime LastSeenUtc,
    string? Ip,
    string? DisplayName = null);

public sealed record ExtensionSessionDto(
    string SessionKey,
    string? Username,
    bool HasProfile,
    bool IsIdentityShared,
    string ShortOpaqueId,
    string Role,
    string LastFeature,
    DateTime FirstSeenUtc,
    DateTime LastSeenUtc,
    string? Ip,
    long RequestCount,
    string? DisplayName = null);

public sealed record ConnectedViewersDto(IReadOnlyList<WebSessionDto> WebSessions, IReadOnlyList<ExtensionSessionDto> ExtensionSessions);

public sealed record RevokeSessionRequest(string? UserId);
