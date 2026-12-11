namespace PenguinTwitchBot.Models.Api.V1;

public sealed record SubscriberDto(
    Guid Id,
    string UserId,
    string Username,
    string DisplayName,
    bool IsActive,
    string Tier,
    bool IsGift,
    string? GifterName,
    int TotalMonths,
    int ConsecutiveMonths,
    DateTime? LastSubUtc,
    DateTime? EndedAtUtc,
    Guid? ViewerId);

public sealed record SubscriberSyncResultDto(
    int TotalTwitchSubscribers,
    int SubPoints,
    int AddedCount,
    int UpdatedCount,
    int MarkedPastCount,
    DateTime CompletedAtUtc);

public sealed record SubscriberSyncStatusDto(bool IsRunning, bool CanCancel, SubscriberSyncResultDto? LastResult, string? LastError);

public sealed record SubscribersPageDto(
    IReadOnlyList<SubscriberDto> Items,
    int TotalCount,
    int CurrentCount,
    int PastCount,
    int Page,
    int PageSize,
    SubscriberSyncStatusDto Sync);

public sealed record UpdateSubscriberMonthsRequest(int TotalMonths, int ConsecutiveMonths);
