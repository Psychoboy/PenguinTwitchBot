using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Games.Records;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/game-records")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed class GameRecordsController(
    IGameScoreService scores,
    IGameNightService gameNights,
    IPrizeWinnerService prizeWinners,
    IDisplayNameResolver names) : ControllerBase
{
    private const int LeaderCount = 50;
    private const int HistoryCount = 50;

    [HttpGet("games")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ScoredGameDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ScoredGameDto>> GetGames() => Ok(ScoredGames.All
        .Select(x => new ScoredGameDto(x.Key, x.Name, x.Record != ScoreRecordKind.None, ScoredGames.RoundGames.Contains(x)))
        .ToList());

    [HttpGet("leaders")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GameLeadersDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GameLeadersDto>> GetLeaders([FromQuery] string game, [FromQuery] string period = "all", [FromQuery] string sort = "best")
    {
        if (ScoredGames.Find(game) is not { } found) return UnknownGame();
        var leaders = await scores.GetLeadersAsync(found, ScoredGames.PeriodStart(period, DateTime.UtcNow), sort, LeaderCount);
        return Ok(new GameLeadersDto([.. leaders.Select(x => new GameLeaderDto(
            x.Rank, x.Name,
            found.Record == ScoreRecordKind.None ? null : ScoredGames.FormatValue(found, x.BestScore, x.BestTime),
            x.Wins, x.Plays))]));
    }

    [HttpDelete("games/{game}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ClearGame(string game)
    {
        if (ScoredGames.Find(game) is not { } found) return UnknownGame();
        if ((await gameNights.GetCurrentAsync())?.Games.Contains(found.Key) == true)
            return Problem(title: "Game night is running", detail: $"End the game night before clearing {found.Name}.", statusCode: StatusCodes.Status409Conflict);
        await scores.ClearAsync(found);
        return NoContent();
    }

    [HttpGet("game-night")]
    [Authorize(Roles = "Streamer, Editor")]
    [ProducesResponseType(typeof(GameNightStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GameNightStateDto>> GetGameNights()
    {
        var current = await gameNights.GetCurrentAsync();
        return Ok(new GameNightStateDto(
            current == null ? null : ToDto(current),
            [.. (await gameNights.GetHistoryAsync(HistoryCount)).Select(ToDto)],
            GameNightService.DefaultPlacePoints));
    }

    [HttpPost("game-night/start")]
    [Authorize(Roles = "Streamer, Editor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> StartGameNight([FromBody] StartGameNightRequest request) =>
        ControlAsync(() => gameNights.StartAsync(request.Name, request.Games, request.PlacePoints));

    [HttpPost("game-night/end")]
    [Authorize(Roles = "Streamer, Editor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> EndGameNight() => ControlAsync(() => gameNights.EndAsync());

    [HttpDelete("game-night/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteGameNight(Guid id)
    {
        await gameNights.DeleteAsync(id);
        return NoContent();
    }

    [HttpGet("winners/{game}")]
    [Authorize(Roles = "Streamer, Editor")]
    [ProducesResponseType(typeof(PrizeWinnersDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PrizeWinnersDto>> GetWinners(string game, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        if (!PrizeGames.IsKnown(game)) return UnknownGame();
        var (items, total) = await prizeWinners.GetAsync(game, search, Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
        var displayNames = await names.ByUserIdsAsync(items.Select(x => x.UserId));
        return Ok(new PrizeWinnersDto([.. items.Select(x => new PrizeWinnerDto(
            x.Id, x.SourceName, x.Username == null ? x.Label : displayNames.Get(x.UserId, x.Label), x.Value, x.Username != null, x.WonAtUtc))], total));
    }

    [HttpDelete("winners/{game}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ClearWinners(string game)
    {
        if (!PrizeGames.IsKnown(game)) return UnknownGame();
        await prizeWinners.ClearAsync(game);
        return NoContent();
    }

    private async Task<IActionResult> ControlAsync(Func<Task> operation)
    {
        try
        {
            await operation();
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Problem(title: "Game night not changed", detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    private ObjectResult UnknownGame() => Problem(title: "Unknown game", statusCode: StatusCodes.Status404NotFound);

    private static GameNightDto ToDto(GameNightView night) => new(
        night.Id, night.Name, [.. night.Games.Select(ScoredGames.NameOf)], night.PlacePoints, night.StartedAtUtc, night.EndedAtUtc, night.Rounds,
        [.. night.Standings.Select(x => new GameNightStandingDto(x.Place, x.Name, x.Points, x.Rounds, x.RoundWins))]);
}
