namespace PenguinTwitchBot.Models.Api.V1;

public sealed record FireworksQueueJobDto(string JobId, int PendingBursts);

public sealed record FireworksQueueRowDto(
    Guid WidgetId,
    string LayoutName,
    bool IsEnabled,
    bool IsConnected,
    int PendingBursts,
    int MaxQueuedBursts,
    int MinLaunchGapMs,
    int RejectedBurstCount,
    IReadOnlyList<FireworksQueueJobDto> Jobs);

public sealed record FireworksQueueStateDto(
    int GlobalMaxQueuedBursts,
    string StandaloneUrl,
    IReadOnlyList<FireworksQueueRowDto> Queues);

public sealed record UpdateFireworksGlobalCapRequest(int GlobalMaxQueuedBursts);
