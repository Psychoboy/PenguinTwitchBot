using PenguinTwitchBot.Bot.Commands.Music;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record MusicPlaylistSummaryDto(
    Guid Id,
    string Name,
    int SongCount);

public sealed record MusicPlaylistDetailDto(
    Guid Id,
    string Name,
    IReadOnlyList<SongItemDto> Songs);

public sealed record RecentlyPlayedSongDto(
    string SongId,
    string Title,
    string Duration,
    string? RequestedBy,
    bool IsInBackupPlaylist);

public sealed record MusicPlaylistRefDto(
    Guid Id,
    string Name);

public sealed record MusicManagerStateDto(
    SongItemDto? CurrentSong,
    bool IsCurrentSongInBackupPlaylist,
    IReadOnlyList<SongItemDto> SongRequests,
    IReadOnlyList<RecentlyPlayedSongDto> RecentlyPlayed,
    IReadOnlyList<MusicPlaylistSummaryDto> Playlists,
    Guid? DefaultPlaylistId,
    IReadOnlyList<Guid> AdditionalPlaylistIds,
    MusicPlaylistDetailDto? CurrentPlaylist);

public sealed record BannedSongDto(
    Guid Id,
    string SongId,
    string Title,
    string Reason,
    string BannedBy,
    DateTime BannedAtUtc);

public sealed record SongCooldownItemDto(
    Guid Id,
    string SongId,
    string Title,
    DateTime CooldownExpiresAtUtc,
    string AddedBy);

public sealed record SongCooldownsStateDto(
    SongCooldownSettings Settings,
    IReadOnlyList<SongCooldownItemDto> ActiveCooldowns);

public sealed record AddMusicSongRequest(string Url);
public sealed record CreatePlaylistRequest(string Name);
public sealed record ImportYouTubePlaylistRequest(string Name, string Url);
public sealed record SetPlaylistSelectionRequest(Guid? DefaultPlaylistId, List<Guid> AdditionalPlaylistIds);
public sealed record BanSongRequest(string SongIdOrUrl, string? Title, string? Reason, bool RemoveFromRequests = false);
public sealed record AddManualSongCooldownRequest(string SongIdOrUrl, string? Title, int DurationMinutes);
public sealed record StealSongRequest(string SongId);
public sealed record CooldownSongRequest(string SongId, string? Title);
public sealed record MusicActionMessageDto(string Message, int? Count = null);
public sealed record NextSongIdDto(string SongId);
