using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/live-games")]
[Produces("application/json")]
public sealed class LiveGamesController(
    IViewerGameActionService viewerGameActionService,
    IEmoteService emoteService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LiveGamesSnapshot), StatusCodes.Status200OK)]
    public async Task<ActionResult<LiveGamesSnapshot>> GetSnapshot(CancellationToken cancellationToken)
    {
        var (userId, username, _) = ResolveCaller();
        var snapshot = await viewerGameActionService.GetLiveGamesSnapshotAsync(userId, username, cancellationToken);
        return Ok(snapshot);
    }

    [HttpPost("fishing/cast")]
    [Authorize]
    [ProducesResponseType(typeof(ViewerFishingCastResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ViewerFishingCastResult>> CastFishingLine(CancellationToken cancellationToken)
    {
        var (userId, username, displayName) = ResolveCaller();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return MissingIdentityProblem();
        }

        var result = await viewerGameActionService.CastFishingLineAsync(userId, username, displayName, cancellationToken);
        return Ok(result);
    }

    [HttpPost("drop-games/{gameType}/join")]
    [Authorize]
    [ProducesResponseType(typeof(ViewerGameActionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ViewerGameActionResult>> JoinDropGame(
        string gameType,
        [FromBody] JoinDropGameRequest? request,
        CancellationToken cancellationToken)
    {
        var (userId, username, displayName) = ResolveCaller();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return MissingIdentityProblem();
        }

        var result = await viewerGameActionService.JoinDropGameAsync(
            gameType,
            userId,
            username,
            displayName,
            request?.InputParam,
            request?.Choice,
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("raffles/{raffleKey}/enter")]
    [Authorize]
    [ProducesResponseType(typeof(ViewerGameActionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ViewerGameActionResult>> EnterRaffle(
        string raffleKey,
        CancellationToken cancellationToken)
    {
        var (userId, username, _) = ResolveCaller();
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(userId))
        {
            return MissingIdentityProblem();
        }

        var result = await viewerGameActionService.EnterRaffleAsync(raffleKey, userId, username, cancellationToken);
        return Ok(result);
    }

    [HttpPost("starship/join")]
    [Authorize]
    [ProducesResponseType(typeof(ViewerGameActionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ViewerGameActionResult>> JoinStarship(CancellationToken cancellationToken)
    {
        var (userId, username, displayName) = ResolveCaller();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return MissingIdentityProblem();
        }

        var result = await viewerGameActionService.JoinStarshipAsync(userId, username, displayName, cancellationToken);
        return Ok(result);
    }

    [HttpPost("starship/vote")]
    [Authorize]
    [ProducesResponseType(typeof(ViewerGameActionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ViewerGameActionResult>> VoteStarship(
        [FromBody] VoteStarshipRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ChoiceId))
        {
            return Problem(
                title: "Invalid vote",
                detail: "A choiceId is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var (userId, username, displayName) = ResolveCaller();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(username))
        {
            return MissingIdentityProblem();
        }

        var result = await viewerGameActionService.VoteStarshipAsync(
            userId,
            username,
            displayName,
            request.ChoiceId,
            request.ConfirmRisk,
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("emotes")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LiveGameEmotesResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<LiveGameEmotesResponseDto>> GetEmotes(
        [FromQuery] string? search = null,
        [FromQuery] int limit = 100)
    {
        limit = Math.Clamp(limit, 1, 200);
        var (userId, _, _) = ResolveCaller();

        var emotesTask = emoteService.GetEmotesForViewerAsync(userId);
        var prioritiesTask = emoteService.GetChannelEmotePrioritiesAsync();
        await Task.WhenAll(emotesTask, prioritiesTask);

        var emotes = emotesTask.Result ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var priorities = prioritiesTask.Result ?? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        IEnumerable<KeyValuePair<string, string>> query = emotes;
        var term = search?.Trim();
        if (!string.IsNullOrWhiteSpace(term))
        {
            query = query
                .Where(kv => kv.Key.Contains(term, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(kv => kv.Key.StartsWith(term, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(kv => priorities.GetValueOrDefault(kv.Key, 0))
                .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            query = query
                .OrderByDescending(kv => priorities.GetValueOrDefault(kv.Key, 0))
                .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase);
        }

        var items = query
            .Take(limit)
            .Select(kv => new LiveGameEmoteDto(kv.Key, kv.Value))
            .ToList();

        return Ok(new LiveGameEmotesResponseDto(items, emotes.Count));
    }

    [HttpPost("emotes/sync")]
    [Authorize]
    [ProducesResponseType(typeof(SyncEmotesResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SyncEmotesResponseDto>> SyncEmotes()
    {
        var (userId, _, _) = ResolveCaller();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return MissingIdentityProblem();
        }

        var result = await emoteService.RefreshViewerEmotesFromStoredTokenAsync(userId, bypassRateLimit: false);
        return Ok(new SyncEmotesResponseDto(result.Success, result.Message));
    }

    private (string? UserId, string? Username, string DisplayName) ResolveCaller()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return (null, null, string.Empty);
        }

        var userId = User.GetTwitchUserId();
        var username = User.Identity.Name ?? User.FindFirst(ClaimTypes.Name)?.Value;
        var displayName = User.FindFirst("DisplayName")?.Value ?? username ?? string.Empty;
        return (userId, username, displayName);
    }

    private ActionResult MissingIdentityProblem() => Problem(
        title: "Unauthorized",
        detail: "Your session is missing Twitch user identity claims. Please sign in again.",
        statusCode: StatusCodes.Status401Unauthorized);
}
