using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Music;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/music")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class MusicController(
    YtPlayer ytPlayer,
    IBannedSongService bannedSongService,
    ISongCooldownService songCooldownService) : ControllerBase
{
    [HttpGet("state")]
    [ProducesResponseType(typeof(MusicManagerStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicManagerStateDto>> GetState()
    {
        var playlistsTask = ytPlayer.Playlists();
        var currentPlaylistTask = ytPlayer.CurrentPlaylist();
        var defaultIdTask = ytPlayer.GetDefaultPlaylistId();
        var additionalIdsTask = ytPlayer.GetAdditionalPlaylistIds();
        var requestsTask = ytPlayer.GetRequestedSongs();
        var recentTask = ytPlayer.GetRecentlyPlayedSongs();
        await Task.WhenAll(playlistsTask, currentPlaylistTask, defaultIdTask, additionalIdsTask, requestsTask, recentTask);

        var current = ytPlayer.GetCurrentSong();
        var isInBackup = current != null && ytPlayer.SongExistsInBackupList(current);

        var currentPl = currentPlaylistTask.Result;
        var currentPlDto = currentPl == null
            ? null
            : new MusicPlaylistDetailDto(
                currentPl.Id,
                currentPl.Name,
                (currentPl.Songs ?? []).Select(MapSong).ToList());

        return Ok(new MusicManagerStateDto(
            CurrentSong: current == null ? null : MapSong(current),
            IsCurrentSongInBackupPlaylist: isInBackup,
            SongRequests: (requestsTask.Result ?? []).Select(MapSong).ToList(),
            RecentlyPlayed: (recentTask.Result ?? [])
                .Select(s => new RecentlyPlayedSongDto(
                    SongId: s.SongId,
                    Title: s.Title,
                    Duration: FormatDuration(s.Duration),
                    RequestedBy: s.RequestedBy,
                    IsInBackupPlaylist: ytPlayer.SongExistsInBackupList(s)))
                .ToList(),
            Playlists: (playlistsTask.Result ?? [])
                .Select(p => new MusicPlaylistSummaryDto(p.Id, p.Name, p.Songs?.Count ?? 0))
                .ToList(),
            DefaultPlaylistId: defaultIdTask.Result,
            AdditionalPlaylistIds: additionalIdsTask.Result ?? [],
            CurrentPlaylist: currentPlDto));
    }

    [HttpPost("player/next")]
    [Authorize(Roles = "Streamer")]
    [ProducesResponseType(typeof(NextSongIdDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<NextSongIdDto>> GetNextSongForPlayer()
    {
        var nextId = await ytPlayer.GetNextSong();
        return Ok(new NextSongIdDto(nextId ?? string.Empty));
    }

    [HttpPost("requests")]
    [ProducesResponseType(typeof(MusicActionMessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicActionMessageDto>> AddSongRequest([FromBody] AddMusicSongRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Url))
        {
            return Problem(title: "Invalid URL", detail: "A song URL or ID is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var admission = await ytPlayer.AddSongToRequestsWithResultAsync(request.Url.Trim());
        return MapAdmissionResult(admission, "Song added to requests.");
    }

    [HttpPost("requests/{songId}/priority")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MoveRequestToNext(string songId)
    {
        await ytPlayer.MoveSongToNext(songId);
        return NoContent();
    }

    [HttpDelete("requests/{songId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveSongRequest(string songId)
    {
        var requests = await ytPlayer.GetRequestedSongs();
        var match = requests.FirstOrDefault(s => string.Equals(s.SongId, songId, StringComparison.Ordinal));
        if (match != null)
        {
            await ytPlayer.RemoveSongRequest(match);
        }

        return NoContent();
    }

    [HttpPost("current/steal")]
    [ProducesResponseType(typeof(MusicActionMessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicActionMessageDto>> StealCurrentSong()
    {
        var current = ytPlayer.GetCurrentSong();
        var status = await ytPlayer.StealSongWithResultAsync(current);
        return MapStealResult(status, current?.Title);
    }

    [HttpPost("current/cooldown")]
    [ProducesResponseType(typeof(MusicActionMessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicActionMessageDto>> CooldownCurrentSong()
    {
        var current = ytPlayer.GetCurrentSong();
        if (current == null)
        {
            return Problem(title: "No song playing", detail: "There is no active song playing.", statusCode: StatusCodes.Status409Conflict);
        }

        var settings = await songCooldownService.GetSettingsAsync();
        await songCooldownService.AddCooldownAsync(
            current.SongId,
            current.Title,
            TimeSpan.FromMinutes(settings.CooldownMinutes),
            User.Identity?.Name ?? "Music UI");

        return Ok(new MusicActionMessageDto($"Added '{current.Title}' to song cooldown ({settings.CooldownMinutes} min)."));
    }

    [HttpPost("playlists")]
    [ProducesResponseType(typeof(MusicActionMessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicActionMessageDto>> CreatePlaylist([FromBody] CreatePlaylistRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Invalid name", detail: "Playlist name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var name = request.Name.Trim();
        await ytPlayer.CreatePlaylist(name);
        return Ok(new MusicActionMessageDto($"Playlist '{name}' created."));
    }

    [HttpPost("playlists/import")]
    [ProducesResponseType(typeof(MusicActionMessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicActionMessageDto>> ImportYouTubePlaylist([FromBody] ImportYouTubePlaylistRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Url))
        {
            return Problem(title: "Invalid input", detail: "Both playlist name and YouTube URL are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var imported = await ytPlayer.ImportYouTubePlaylist(request.Name.Trim(), request.Url.Trim());
        return Ok(new MusicActionMessageDto($"Imported {imported} new songs into '{request.Name.Trim()}'.", imported));
    }

    [HttpGet("playlists/{playlistId:guid}")]
    [ProducesResponseType(typeof(MusicPlaylistDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicPlaylistDetailDto>> GetPlaylist(Guid playlistId)
    {
        var playlist = await ytPlayer.GetPlayList(playlistId);
        if (playlist == null)
        {
            return Problem(title: "Not found", detail: "Playlist not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(new MusicPlaylistDetailDto(
            playlist.Id,
            playlist.Name,
            (playlist.Songs ?? []).Select(MapSong).ToList()));
    }

    [HttpDelete("playlists/{playlistId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeletePlaylist(Guid playlistId)
    {
        await ytPlayer.DeletePlaylist(playlistId);
        return NoContent();
    }

    [HttpPut("playlists/selection")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetPlaylistSelection([FromBody] SetPlaylistSelectionRequest request)
    {
        var additional = (request.AdditionalPlaylistIds ?? [])
            .Where(id => id != Guid.Empty && id != request.DefaultPlaylistId)
            .Distinct()
            .ToList();
        await ytPlayer.SetPlaylists(request.DefaultPlaylistId, additional);
        return NoContent();
    }

    [HttpPost("playlists/refresh-unplayed")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RefreshUnplayedSongs()
    {
        await ytPlayer.RefreshUnplayedSongs();
        return NoContent();
    }

    [HttpGet("songs/{songId}/playlists")]
    [ProducesResponseType(typeof(IReadOnlyList<MusicPlaylistRefDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MusicPlaylistRefDto>>> GetPlaylistsForSong(string songId)
    {
        if (string.IsNullOrWhiteSpace(songId))
        {
            return Ok(Array.Empty<MusicPlaylistRefDto>());
        }

        var playlists = await ytPlayer.GetPlaylistsContainingSong(songId.Trim(), null);
        return Ok(playlists
            .OrderBy(kvp => kvp.Value, StringComparer.OrdinalIgnoreCase)
            .Select(kvp => new MusicPlaylistRefDto(kvp.Key, kvp.Value))
            .ToList());
    }

    [HttpPost("songs/steal")]
    [ProducesResponseType(typeof(MusicActionMessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicActionMessageDto>> StealSong([FromBody] StealSongRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SongId))
        {
            return Problem(title: "Invalid song", detail: "Song ID is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var song = await FindSongByIdAsync(request.SongId.Trim());
        if (song == null)
        {
            return Problem(title: "Song not found", detail: "Song was not found in recent history, queue, or active playlist.", statusCode: StatusCodes.Status404NotFound);
        }

        var status = await ytPlayer.StealSongWithResultAsync(song);
        return MapStealResult(status, song.Title);
    }

    [HttpPost("songs/cooldown")]
    [ProducesResponseType(typeof(MusicActionMessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicActionMessageDto>> CooldownSong([FromBody] CooldownSongRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SongId))
        {
            return Problem(title: "Invalid song", detail: "Song ID is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var settings = await songCooldownService.GetSettingsAsync();
        var title = string.IsNullOrWhiteSpace(request.Title) ? request.SongId.Trim() : request.Title.Trim();
        await songCooldownService.AddCooldownAsync(
            request.SongId.Trim(),
            title,
            TimeSpan.FromMinutes(settings.CooldownMinutes),
            User.Identity?.Name ?? "Music UI");

        return Ok(new MusicActionMessageDto($"Added '{title}' to song cooldown ({settings.CooldownMinutes} min)."));
    }

    [HttpPost("songs/{songId}/queue")]
    [ProducesResponseType(typeof(MusicActionMessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MusicActionMessageDto>> QueuePlaylistSong(string songId)
    {
        var song = await FindSongByIdAsync(songId);
        if (song == null)
        {
            return Problem(title: "Song not found", detail: "Song was not found in the active playlist or recently played list.", statusCode: StatusCodes.Status404NotFound);
        }

        var admission = await ytPlayer.AddSongToQueueWithResultAsync(song.CreateDeepCopy());
        return MapAdmissionResult(admission, $"Queued '{song.Title}'.");
    }

    [HttpDelete("playlists/{playlistId:guid}/songs/{songId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveSongFromPlaylist(Guid playlistId, string songId)
    {
        var playlist = await ytPlayer.GetPlayList(playlistId);
        if (playlist == null)
        {
            return Problem(title: "Not found", detail: "Playlist not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var song = playlist.Songs?.FirstOrDefault(s => string.Equals(s.SongId, songId, StringComparison.Ordinal));
        if (song != null)
        {
            await ytPlayer.RemoveSongFromPlaylist(song, playlistId);
        }

        return NoContent();
    }

    [HttpDelete("songs/{songId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveSong(string songId)
    {
        var currentPl = await ytPlayer.CurrentPlaylist();
        var song = currentPl?.Songs?.FirstOrDefault(s => string.Equals(s.SongId, songId, StringComparison.Ordinal));
        if (song != null)
        {
            await ytPlayer.RemoveSong(song);
        }

        return NoContent();
    }

    [HttpGet("banned")]
    [ProducesResponseType(typeof(IReadOnlyList<BannedSongDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BannedSongDto>>> GetBannedSongs()
    {
        var banned = await bannedSongService.GetBannedSongsAsync();
        return Ok(banned.Select(b => new BannedSongDto(
            b.Id,
            b.SongId,
            b.Title,
            b.Reason,
            b.BannedBy,
            DateTime.SpecifyKind(b.BannedAt, DateTimeKind.Utc))).ToList());
    }

    [HttpPost("banned")]
    [ProducesResponseType(typeof(BannedSongDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BannedSongDto>> BanSong([FromBody] BanSongRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SongIdOrUrl))
        {
            return Problem(title: "Invalid input", detail: "Enter a YouTube URL or video ID.", statusCode: StatusCodes.Status400BadRequest);
        }

        var banned = await bannedSongService.BanSongAsync(
            request.SongIdOrUrl.Trim(),
            request.Title?.Trim(),
            request.Reason?.Trim() ?? string.Empty,
            User.Identity?.Name ?? "UI");

        if (banned == null)
        {
            return Problem(title: "Unrecognized song", detail: "Could not find a YouTube video ID in that input.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.RemoveFromRequests)
        {
            var requests = await ytPlayer.GetRequestedSongs();
            var match = requests.FirstOrDefault(s => string.Equals(s.SongId, banned.SongId, StringComparison.Ordinal));
            if (match != null)
            {
                await ytPlayer.RemoveSongRequest(match);
            }
        }

        return Ok(new BannedSongDto(
            banned.Id,
            banned.SongId,
            banned.Title,
            banned.Reason,
            banned.BannedBy,
            DateTime.SpecifyKind(banned.BannedAt, DateTimeKind.Utc)));
    }

    [HttpDelete("banned/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UnbanSong(Guid id)
    {
        await bannedSongService.UnbanSongAsync(id);
        return NoContent();
    }

    [HttpGet("cooldowns")]
    [ProducesResponseType(typeof(SongCooldownsStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SongCooldownsStateDto>> GetCooldowns()
    {
        var settingsTask = songCooldownService.GetSettingsAsync();
        var activeTask = songCooldownService.GetActiveCooldownsAsync();
        await Task.WhenAll(settingsTask, activeTask);

        var items = activeTask.Result
            .Select(c => new SongCooldownItemDto(
                c.Id,
                c.SongId,
                c.Title,
                DateTime.SpecifyKind(c.CooldownExpiresAt, DateTimeKind.Utc),
                c.AddedBy))
            .ToList();

        return Ok(new SongCooldownsStateDto(settingsTask.Result, items));
    }

    [HttpPut("cooldowns/settings")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveCooldownSettings([FromBody] SongCooldownSettings settings)
    {
        settings.CooldownMinutes = Math.Clamp(settings.CooldownMinutes, 1, 10080);
        await songCooldownService.SaveSettingsAsync(settings);
        return NoContent();
    }

    [HttpPost("cooldowns")]
    [ProducesResponseType(typeof(SongCooldownItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SongCooldownItemDto>> AddManualCooldown([FromBody] AddManualSongCooldownRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SongIdOrUrl))
        {
            return Problem(title: "Invalid input", detail: "Enter a YouTube URL or video ID.", statusCode: StatusCodes.Status400BadRequest);
        }

        var minutes = Math.Clamp(request.DurationMinutes, 1, 10080);
        var added = await songCooldownService.AddCooldownAsync(
            request.SongIdOrUrl.Trim(),
            request.Title?.Trim(),
            TimeSpan.FromMinutes(minutes),
            User.Identity?.Name ?? "UI");

        if (added == null)
        {
            return Problem(title: "Unrecognized song", detail: "Could not resolve a YouTube video ID from that input.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new SongCooldownItemDto(
            added.Id,
            added.SongId,
            added.Title,
            DateTime.SpecifyKind(added.CooldownExpiresAt, DateTimeKind.Utc),
            added.AddedBy));
    }

    [HttpDelete("cooldowns/{songId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ClearSongCooldown(string songId)
    {
        await songCooldownService.ClearCooldownAsync(songId);
        return NoContent();
    }

    [HttpDelete("cooldowns")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ClearAllSongCooldowns()
    {
        await songCooldownService.ClearAllCooldownsAsync();
        return NoContent();
    }

    private ActionResult<MusicActionMessageDto> MapAdmissionResult(YtPlayer.SongAdmissionStatus status, string addedMessage) =>
        status switch
        {
            YtPlayer.SongAdmissionStatus.Added => Ok(new MusicActionMessageDto(addedMessage)),
            YtPlayer.SongAdmissionStatus.Banned => Problem(
                title: "Song banned",
                detail: "That song is banned and cannot be queued.",
                statusCode: StatusCodes.Status409Conflict),
            YtPlayer.SongAdmissionStatus.OnCooldown => Problem(
                title: "Song on cooldown",
                detail: "That song is currently on cooldown.",
                statusCode: StatusCodes.Status409Conflict),
            _ => Problem(
                title: "Song not found",
                detail: "Could not find a playable YouTube video for that input.",
                statusCode: StatusCodes.Status404NotFound),
        };

    private ActionResult<MusicActionMessageDto> MapStealResult(YtPlayer.StealSongStatus status, string? songTitle) =>
        status switch
        {
            YtPlayer.StealSongStatus.Added => Ok(new MusicActionMessageDto(
                string.IsNullOrWhiteSpace(songTitle)
                    ? "Added song to default playlist."
                    : $"Added '{songTitle}' to default playlist.")),
            YtPlayer.StealSongStatus.AlreadyInPlaylist => Ok(new MusicActionMessageDto(
                string.IsNullOrWhiteSpace(songTitle)
                    ? "Song is already in the default playlist."
                    : $"'{songTitle}' is already in the default playlist.")),
            YtPlayer.StealSongStatus.NoDefaultPlaylist => Problem(
                title: "No default playlist",
                detail: "No default playlist is configured. Select a default playlist first.",
                statusCode: StatusCodes.Status409Conflict),
            _ => Problem(
                title: "No song playing",
                detail: "There is no active song to add to the default playlist.",
                statusCode: StatusCodes.Status409Conflict),
        };

    private async Task<Song?> FindSongByIdAsync(string songId)
    {
        var currentPl = await ytPlayer.CurrentPlaylist();
        var match = currentPl?.Songs?.FirstOrDefault(s => string.Equals(s.SongId, songId, StringComparison.Ordinal));
        if (match != null)
        {
            return match;
        }

        var recent = await ytPlayer.GetRecentlyPlayedSongs();
        match = recent?.FirstOrDefault(s => string.Equals(s.SongId, songId, StringComparison.Ordinal));
        if (match != null)
        {
            return match;
        }

        var requests = await ytPlayer.GetRequestedSongs();
        match = requests?.FirstOrDefault(s => string.Equals(s.SongId, songId, StringComparison.Ordinal));
        if (match != null)
        {
            return match;
        }

        var current = ytPlayer.GetCurrentSong();
        if (current != null && string.Equals(current.SongId, songId, StringComparison.Ordinal))
        {
            return current;
        }

        return null;
    }

    private static string FormatDuration(TimeSpan duration) =>
        duration.TotalHours >= 1
            ? duration.ToString(@"h\:mm\:ss")
            : duration.ToString(@"m\:ss");

    private static SongItemDto MapSong(Song song) =>
        new(
            SongId: song.SongId,
            Title: song.Title,
            Duration: FormatDuration(song.Duration),
            RequestedBy: song.RequestedBy);
}
