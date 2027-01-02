namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ViewerSummaryDto(
    Guid Id,
    string Username,
    string DisplayName,
    string Title,
    bool IsSubscriber,
    bool IsModerator,
    bool IsVip,
    DateTime? LastSeenUtc,
    string? MatchedPreviousName = null);

public sealed record ViewerSearchResponse(IReadOnlyList<ViewerSummaryDto> Items, bool Truncated);

public sealed record ViewerRankDto(long Value, int Rank);

public sealed record ViewerPointRankDto(Guid PointTypeId, string PointTypeName, long Points, int Rank);

public sealed record ViewerSubscriptionDto(
    bool IsActive,
    string Tier,
    bool IsGift,
    string? GifterName,
    int TotalMonths,
    int ConsecutiveMonths,
    DateTime? LastSubUtc,
    DateTime? EndedAtUtc);

public sealed record ViewerProfileDto(
    Guid Id,
    string UserId,
    string Username,
    string DisplayName,
    string Title,
    bool IsBroadcaster,
    bool IsModerator,
    bool IsVip,
    bool IsSubscriber,
    DateTime? LastSeenUtc,
    DateTime? FollowedUtc,
    DateTime? AccountCreatedUtc,
    ViewerRankDto? Messages,
    ViewerRankDto? WatchTimeSeconds,
    string WatchTime,
    IReadOnlyList<ViewerPointRankDto> Points,
    ViewerSubscriptionDto? Subscription,
    IReadOnlyList<ViewerNameChangeDto> NameHistory);

public sealed record ViewerNameChangeDto(
    Guid Id,
    string OldUsername,
    string NewUsername,
    string OldDisplayName,
    string NewDisplayName,
    DateTime ChangedUtc);

public sealed record UpdateViewerTitleRequest(string? Title);

public sealed record ViewerChatMessageDto(string Id, string Message, DateTime? CreatedUtc);

public sealed record ViewerChatPageDto(IReadOnlyList<ViewerChatMessageDto> Items, int TotalCount, int Page, int PageSize);

public sealed record IpLogDto(string Username, string Ip, int Count, DateTime LastUsedUtc);

public sealed record ViewerIpLogsDto(IReadOnlyList<IpLogDto> Connections, IReadOnlyList<IpLogDto> SharedAccounts);

public sealed record SharedIpPairDto(string User1, string User2, bool User1Excluded, bool User2Excluded);
