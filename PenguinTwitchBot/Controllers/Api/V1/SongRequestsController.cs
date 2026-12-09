using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Music;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Models;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/song-requests")]
[Produces("application/json")]
public sealed class SongRequestsController(
    YtPlayer ytPlayer,
    ICommandHandler commandHandler,
    Leaderboards leaderboards,
    ISongCooldownService songCooldownService) : ControllerBase
{
    private const int MaxPageSize = 100;

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SongRequestsStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SongRequestsStateDto>> GetState()
    {
        var current = ytPlayer.GetCurrentSong();
        var queue = await ytPlayer.GetRequestedSongs();
        var recentlyPlayed = await ytPlayer.GetRecentlyPlayedSongs();
        var srCommand = await commandHandler.GetDefaultCommandFromDb("sr");
        var srCommandName = srCommand?.Disabled == true
            ? null
            : srCommand?.CustomCommandName ?? "sr";

        return Ok(new SongRequestsStateDto(
            CurrentSong: current != null ? ToDto(current) : null,
            Queue: queue.Select(ToDto).ToList(),
            RecentlyPlayed: recentlyPlayed.Select(ToDto).ToList(),
            SongRequestCommandName: srCommandName));
    }

    [HttpGet("top")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TopRequestedSongsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TopRequestedSongsResponseDto>> GetTopRequested(
        [FromQuery] int months = 3,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        months = months < 0 ? 0 : months;

        var filter = new PaginationFilter
        {
            Page = page - 1,
            Count = pageSize
        };

        var response = await leaderboards.GetSongs(months, filter);
        var items = response.Data
            .Select(s => new TopRequestedSongDto(
                Ranking: s.Ranking,
                SongId: s.SongId,
                Title: s.Title,
                Duration: FormatDuration(s.Duration),
                RequestedCount: s.RequestedCount))
            .ToList();

        return Ok(new TopRequestedSongsResponseDto(items, response.TotalItems, page, pageSize, months));
    }

    [HttpPost("cooldowns")]
    [Authorize(Roles = "Streamer,Editor")]
    [ProducesResponseType(typeof(AddSongCooldownResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AddSongCooldownResponseDto>> AddToCooldown([FromBody] AddSongCooldownRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SongId) || string.IsNullOrWhiteSpace(request.Title))
        {
            return Problem(
                title: "Invalid song cooldown request",
                detail: "Both songId and title are required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var settings = await songCooldownService.GetSettingsAsync();
        await songCooldownService.AddCooldownAsync(
            request.SongId,
            request.Title,
            TimeSpan.FromMinutes(settings.CooldownMinutes),
            string.IsNullOrWhiteSpace(request.Source) ? "Song Requests UI" : request.Source);

        return Ok(new AddSongCooldownResponseDto(
            Message: $"Added '{request.Title}' to song cooldown ({settings.CooldownMinutes} min).",
            CooldownMinutes: settings.CooldownMinutes));
    }

    private static SongItemDto ToDto(Song song) => new(
        SongId: song.SongId,
        Title: song.Title,
        Duration: FormatDuration(song.Duration),
        RequestedBy: song.RequestedBy);

    private static string FormatDuration(TimeSpan duration) =>
        duration.TotalHours >= 1
            ? duration.ToString(@"h\:mm\:ss")
            : duration.ToString(@"m\:ss");
}
