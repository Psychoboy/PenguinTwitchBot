namespace PenguinTwitchBot.Models.Api.V1;

public sealed record PersistedFollowerDto(
    Guid Id,
    string Username,
    string DisplayName,
    DateTime? FollowDateUtc,
    Guid? ViewerId,
    DateTime? LastSeenUtc,
    bool IsSub,
    bool IsVip,
    bool IsMod,
    bool IsBroadcaster);

public sealed record FollowerSyncResultDto(
    int TotalTwitchFollowers,
    int AddedCount,
    int UpdatedCount,
    int ExistingCount,
    int TotalPersistedFollowers,
    int RemovedCount,
    bool RemovedUnfollowed,
    DateTime CompletedAtUtc);

public sealed record FollowerSyncProgressDto(int FetchedCount, int TotalExpected);

public sealed record FollowerSyncStatusDto(
    bool IsRunning,
    bool CanCancel,
    bool StartedHere,
    bool? RemovesUnfollowed,
    FollowerSyncProgressDto? Progress,
    FollowerSyncResultDto? LastResult,
    string? LastError);

public sealed record PersistedFollowersPageDto(
    IReadOnlyList<PersistedFollowerDto> Items,
    int TotalCount,
    int PersistedCount,
    int Page,
    int PageSize);

public sealed record FollowerLookupSettingDto(bool CheckLocalTableFirst);

public sealed record FollowerScheduleDto(bool Enabled, int IntervalDays, bool RemoveUnfollowed, DateTime? LastScheduledRunUtc, DateTime? NextScheduledRunUtc);

public sealed record SaveFollowerScheduleRequest(bool Enabled, int IntervalDays, bool RemoveUnfollowed);

public sealed record StartFollowerSyncRequest(bool RemoveUnfollowed);
