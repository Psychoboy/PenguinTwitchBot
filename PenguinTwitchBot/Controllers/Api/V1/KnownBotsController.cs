using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Database.Bot.Core;
using PenguinTwitchBot.Database.Bot.Models;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record KnownBotDto(Guid Id, string Username);

public sealed record AddKnownBotRequest(string? Username);

[ApiController]
[Route("api/v1/known-bots")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Moderator")]
public sealed partial class KnownBotsController(IKnownBots knownBots) : ControllerBase
{
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [GeneratedRegex("^[a-z0-9_]{1,25}$")]
    private static partial Regex UsernamePattern();

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<KnownBotDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<KnownBotDto>> GetAll() =>
        Ok(knownBots.GetKnownBots()
            .OrderBy(b => b.Username, StringComparer.OrdinalIgnoreCase)
            .Select(b => new KnownBotDto(b.Id, b.Username))
            .ToList());

    [HttpPost]
    [ProducesResponseType(typeof(KnownBotDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<KnownBotDto>> Add([FromBody] AddKnownBotRequest? request)
    {
        var username = UsernameNormalizer.Normalize(request?.Username?.Trim().TrimStart('@'));
        if (!UsernamePattern().IsMatch(username))
        {
            return Problem(
                title: "Invalid request",
                detail: "Enter a valid Twitch username (letters, numbers, and underscores, up to 25 characters).",
                statusCode: StatusCodes.Status400BadRequest);
        }

        await WriteLock.WaitAsync();
        try
        {
            if (knownBots.GetKnownBots().Any(b => b.Username.Equals(username, StringComparison.OrdinalIgnoreCase)))
            {
                return Problem(
                    title: "Already known",
                    detail: $"'{username}' is already registered as a known bot.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            var bot = new KnownBot { Id = Guid.CreateVersion7(), Username = username };
            await knownBots.AddKnownBot(bot);
            return Created($"/api/v1/known-bots/{bot.Id}", new KnownBotDto(bot.Id, bot.Username));
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid id)
    {
        await WriteLock.WaitAsync();
        try
        {
            var bot = knownBots.GetKnownBots().FirstOrDefault(b => b.Id == id);
            if (bot is null)
            {
                return Problem(title: "Not found", detail: "That known bot no longer exists.", statusCode: StatusCodes.Status404NotFound);
            }

            await knownBots.RemoveKnownBot(bot);
            return NoContent();
        }
        finally
        {
            WriteLock.Release();
        }
    }
}
