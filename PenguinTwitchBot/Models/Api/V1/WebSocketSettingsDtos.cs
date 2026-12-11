namespace PenguinTwitchBot.Models.Api.V1;

public sealed record WebSocketClientDto(
    Guid Id,
    string DisplayName,
    string State,
    int SentMessages,
    int DroppedMessages,
    int PeakPendingMessages,
    IReadOnlyList<string> Topics);

public sealed record WebSocketStatusDto(
    int GlobalQueueDepth,
    int GlobalQueueCapacity,
    int PerSocketQueueCapacity,
    int MaxGlobalQueueCapacity,
    int MaxPerSocketQueueCapacity,
    IReadOnlyList<WebSocketClientDto> Connections);

public sealed record SaveWebSocketSettingsRequest(int? GlobalQueueCapacity, int? PerSocketQueueCapacity);
