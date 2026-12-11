namespace PenguinTwitchBot.Models.Api.V1;

public sealed record RaidHistoryRowDto(
    Guid? Id,
    string UserId,
    string Name,
    string DisplayName,
    int TotalIncomingRaids,
    int TotalIncomingRaidViewers,
    int TotalOutgoingRaids,
    int TotalOutgoingRaidViewers,
    bool IsOnline,
    DateTime? LastIncomingRaidUtc,
    DateTime? LastOutgoingRaidUtc,
    string LastGame,
    bool IsStreamTeamMember,
    IReadOnlyList<string> StreamTeamNames,
    bool IsHistoryEntry);

public sealed record RaidHistoryStateDto(bool ShowLiveTeamMembers, IReadOnlyList<RaidHistoryRowDto> Items);

public sealed record UpdateRaidHistorySettingsRequest(bool ShowLiveTeamMembers);

public sealed record PruneRaidHistoryRequest(int Days);

public sealed record PruneRaidHistoryResponse(int Removed);

public sealed record StartRaidRequest(string Name);
