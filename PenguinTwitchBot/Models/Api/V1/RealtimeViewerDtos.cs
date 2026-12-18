namespace PenguinTwitchBot.Models.Api.V1;

public sealed record SongItemDto(
    string SongId,
    string Title,
    string Duration,
    string RequestedBy);

public sealed record SongRequestsStateDto(
    SongItemDto? CurrentSong,
    IReadOnlyList<SongItemDto> Queue,
    IReadOnlyList<SongItemDto> RecentlyPlayed,
    string? SongRequestCommandName);

public sealed record TopRequestedSongDto(
    int Ranking,
    string SongId,
    string Title,
    string Duration,
    int RequestedCount);

public sealed record TopRequestedSongsResponseDto(
    IReadOnlyList<TopRequestedSongDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int Months);

public sealed record AddSongCooldownRequest(
    string SongId,
    string Title,
    string? Source = null);

public sealed record AddSongCooldownResponseDto(
    string Message,
    int CooldownMinutes);

public sealed record GiveawayBonusDto(
    bool Enabled,
    string PointTypeName,
    bool StreamOnline,
    bool AlreadyClaimed);

public sealed record GiveawayViewerEntryDto(
    long AvailablePoints,
    long UserEntries,
    int PointsPerEntry,
    long MaxAffordableEntries,
    bool StaleSession);

public sealed record GiveawayStateDto(
    bool FeatureEnabled,
    bool IsClosed,
    string PointTypeName,
    string BroadcasterName,
    string Prize,
    string? ImageUrl,
    string PrizeAdditionalDetailsHtml,
    int EntrantsCount,
    int EntriesCount,
    bool TwitchEventsBonusEnabled,
    int TicketsPerSub,
    int BitsPer100,
    string PassiveEarningsHtml,
    string RulesHtml,
    string CooldownsHtml,
    string TermsHtml,
    GiveawayBonusDto Bonus,
    GiveawayViewerEntryDto? ViewerEntry);

public sealed record EnterGiveawayRequest(int Amount);

public sealed record EnterGiveawayResponseDto(
    string Message,
    GiveawayViewerEntryDto ViewerEntry,
    int EntrantsCount,
    int EntriesCount);

public sealed record JoinDropGameRequest(string? InputParam = null, int? Choice = null);

public sealed record VoteStarshipRequest(string ChoiceId, bool ConfirmRisk = false);

public sealed record LiveGameEmoteDto(string Name, string Url);

public sealed record LiveGameEmotesResponseDto(
    IReadOnlyList<LiveGameEmoteDto> Items,
    int TotalCount);

public sealed record SyncEmotesResponseDto(bool Success, string Message);
