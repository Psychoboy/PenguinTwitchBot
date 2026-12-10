using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Core;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record AutoShoutoutDto(
    Guid Id,
    string Name,
    string? CustomMessage,
    bool AutoPlayClip,
    bool UseAi,
    string AdditionalPrompt,
    DateTime? LastShoutoutUtc);

public sealed record SaveAutoShoutoutRequest(
    string Name,
    string? CustomMessage,
    bool AutoPlayClip,
    bool UseAi,
    string? AdditionalPrompt);

public sealed record StreamTeamMemberDto(
    string UserId,
    string Login,
    string DisplayName,
    IReadOnlyList<string> TeamNames,
    bool IsConfigured);

public sealed record BulkAddAutoShoutoutsRequest(IReadOnlyList<string>? Names, bool AutoPlayClip, bool UseAi);

public sealed record BulkAddAutoShoutoutsResponse(IReadOnlyList<string> Added, IReadOnlyList<string> Skipped);

[ApiController]
[Route("api/v1/auto-shoutouts")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class AutoShoutoutsController(
    IAutoShoutoutService shoutoutService,
    ITwitchService twitchService) : ControllerBase
{
    public const int MaxBulkAdd = 100;
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AutoShoutoutDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AutoShoutoutDto>>> GetAll()
    {
        var items = await shoutoutService.GetAutoShoutoutsAsync();
        return Ok(items.Select(Map).ToList());
    }

    [HttpGet("team")]
    [ProducesResponseType(typeof(IReadOnlyList<StreamTeamMemberDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StreamTeamMemberDto>>> GetTeamMembers()
    {
        var members = await twitchService.GetStreamTeamMembersAsync();
        var configured = (await shoutoutService.GetAutoShoutoutsAsync())
            .Select(x => x.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Ok(members
            .Where(m => !string.IsNullOrWhiteSpace(m.UserLogin))
            .GroupBy(m => m.UserLogin, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .Select(m => new StreamTeamMemberDto(
                m.UserId,
                UsernameNormalizer.Normalize(m.UserLogin),
                string.IsNullOrWhiteSpace(m.DisplayName) ? m.UserLogin : m.DisplayName,
                m.TeamNames,
                configured.Contains(m.UserLogin)))
            .OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList());
    }

    [HttpPost("bulk")]
    [ProducesResponseType(typeof(BulkAddAutoShoutoutsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkAddAutoShoutoutsResponse>> BulkAdd([FromBody] BulkAddAutoShoutoutsRequest? request)
    {
        if (request?.Names is null || request.Names.Count == 0)
        {
            return Problem(title: "Invalid request", detail: "At least one username is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Names.Count > MaxBulkAdd)
        {
            return Problem(title: "Invalid request", detail: $"At most {MaxBulkAdd} streamers can be added at once.", statusCode: StatusCodes.Status400BadRequest);
        }

        var added = new List<string>();
        var skipped = new List<string>();
        await WriteLock.WaitAsync();
        try
        {
            var existing = (await shoutoutService.GetAutoShoutoutsAsync())
                .Select(x => x.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var raw in request.Names)
            {
                var name = NormalizeName(raw);
                if (name.Length == 0 || !existing.Add(name))
                {
                    if (name.Length > 0) skipped.Add(name);
                    continue;
                }

                await shoutoutService.AddAutoShoutout(new AutoShoutout
                {
                    Name = name,
                    AutoPlayClip = request.AutoPlayClip,
                    UseAi = request.UseAi,
                });
                added.Add(name);
            }
        }
        finally
        {
            WriteLock.Release();
        }

        return Ok(new BulkAddAutoShoutoutsResponse(added, skipped));
    }

    [HttpPost]
    [ProducesResponseType(typeof(AutoShoutoutDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AutoShoutoutDto>> Create([FromBody] SaveAutoShoutoutRequest? request)
    {
        var name = NormalizeName(request?.Name);
        if (request is null || name.Length == 0)
        {
            return InvalidName();
        }

        await WriteLock.WaitAsync();
        try
        {
            var existing = await shoutoutService.GetAutoShoutoutsAsync();
            if (existing.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return Duplicate(name);
            }

            var entity = new AutoShoutout { Name = name };
            Apply(entity, request);
            await shoutoutService.AddAutoShoutout(entity);
            return Created($"/api/v1/auto-shoutouts/{entity.Id}", Map(entity));
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(AutoShoutoutDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AutoShoutoutDto>> Update(Guid id, [FromBody] SaveAutoShoutoutRequest? request)
    {
        var name = NormalizeName(request?.Name);
        if (request is null || name.Length == 0)
        {
            return InvalidName();
        }

        await WriteLock.WaitAsync();
        try
        {
            var entity = await shoutoutService.GetAutoShoutoutAsync(id);
            if (entity is null)
            {
                return NotFoundProblem();
            }

            var existing = await shoutoutService.GetAutoShoutoutsAsync();
            if (existing.Any(x => x.Id != id && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return Duplicate(name);
            }

            entity.Name = name;
            Apply(entity, request);
            await shoutoutService.UpdateAutoShoutoutAsync(entity);
            return Ok(Map(entity));
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var entity = await shoutoutService.GetAutoShoutoutAsync(id);
        if (entity is null)
        {
            return NotFoundProblem();
        }

        await shoutoutService.DeleteAutoShoutout(entity);
        return NoContent();
    }

    private static string NormalizeName(string? name) =>
        UsernameNormalizer.Normalize(name?.Trim().TrimStart('@'));

    private static void Apply(AutoShoutout entity, SaveAutoShoutoutRequest request)
    {
        entity.CustomMessage = string.IsNullOrWhiteSpace(request.CustomMessage) ? null : request.CustomMessage.Trim();
        entity.AutoPlayClip = request.AutoPlayClip;
        entity.UseAi = request.UseAi;
        entity.AdditionalPrompt = request.AdditionalPrompt?.Trim() ?? string.Empty;
    }

    private ObjectResult InvalidName() =>
        Problem(title: "Invalid request", detail: "A streamer username is required.", statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult Duplicate(string name) =>
        Problem(title: "Duplicate shoutout", detail: $"A shoutout for '{name}' already exists.", statusCode: StatusCodes.Status409Conflict);

    private ObjectResult NotFoundProblem() =>
        Problem(title: "Not found", detail: "That auto shoutout no longer exists.", statusCode: StatusCodes.Status404NotFound);

    private static AutoShoutoutDto Map(AutoShoutout x) => new(
        x.Id,
        x.Name,
        x.CustomMessage,
        x.AutoPlayClip,
        x.UseAi,
        x.AdditionalPrompt,
        x.LastShoutout == DateTime.MinValue ? null : DateTime.SpecifyKind(x.LastShoutout, DateTimeKind.Utc));
}
