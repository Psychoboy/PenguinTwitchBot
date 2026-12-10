using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Database.Bot.Models.Obs;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record ObsConnectionDto(
    Guid Id,
    string Name,
    string Url,
    bool HasPassword,
    bool Enabled,
    bool IsConnected,
    DateTime? LastConnectedUtc,
    string? LastError);

/// <summary>A null password on update keeps the stored one; an empty string clears it.</summary>
public sealed record SaveObsConnectionRequest(string? Name, string? Url, string? Password, bool Enabled);

public sealed record ObsConnectionEnabledRequest(bool Enabled);

public sealed record ObsConnectionTestResultDto(bool Success);

[ApiController]
[Route("api/v1/admin/obs-connections")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ObsConnectionsController(IOBSConnectionManager connectionManager) : ControllerBase
{
    public const int MaxNameLength = 100;
    public const int MaxUrlLength = 500;
    public const int MaxPasswordLength = 500;
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ObsConnectionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ObsConnectionDto>>> GetAll() =>
        Ok((await connectionManager.GetAllConnectionsAsync()).Select(Map).ToList());

    [HttpPost]
    [ProducesResponseType(typeof(ObsConnectionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ObsConnectionDto>> Create([FromBody] SaveObsConnectionRequest? request)
    {
        var error = Validate(request);
        if (error is not null) return BadRequestProblem(error);

        await WriteLock.WaitAsync();
        try
        {
            var created = await connectionManager.CreateConnectionAsync(new OBSConnection
            {
                Id = Guid.CreateVersion7(),
                Name = request!.Name!.Trim(),
                Url = request.Url!.Trim(),
                Password = request.Password ?? string.Empty,
                Enabled = request.Enabled,
            });
            return StatusCode(StatusCodes.Status201Created, Map(created));
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ObsConnectionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ObsConnectionDto>> Update(Guid id, [FromBody] SaveObsConnectionRequest? request)
    {
        var error = Validate(request);
        if (error is not null) return BadRequestProblem(error);

        await WriteLock.WaitAsync();
        try
        {
            var existing = await connectionManager.GetConnectionAsync(id);
            if (existing is null) return NotFoundProblem();

            existing.Name = request!.Name!.Trim();
            existing.Url = request.Url!.Trim();
            existing.Password = request.Password ?? existing.Password;
            existing.Enabled = request.Enabled;
            return Ok(Map(await connectionManager.UpdateConnectionAsync(existing)));
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpPut("{id:guid}/enabled")]
    [ProducesResponseType(typeof(ObsConnectionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ObsConnectionDto>> SetEnabled(Guid id, [FromBody] ObsConnectionEnabledRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");

        await WriteLock.WaitAsync();
        try
        {
            var existing = await connectionManager.GetConnectionAsync(id);
            if (existing is null) return NotFoundProblem();

            existing.Enabled = request.Enabled;
            return Ok(Map(await connectionManager.UpdateConnectionAsync(existing)));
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
        await WriteLock.WaitAsync();
        try
        {
            if (await connectionManager.GetConnectionAsync(id) is null) return NotFoundProblem();
            await connectionManager.DeleteConnectionAsync(id);
            return NoContent();
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpPost("{id:guid}/test")]
    [ProducesResponseType(typeof(ObsConnectionTestResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ObsConnectionTestResultDto>> Test(Guid id)
    {
        var existing = await connectionManager.GetConnectionAsync(id);
        if (existing is null) return NotFoundProblem();

        return Ok(new ObsConnectionTestResultDto(await connectionManager.TestConnectionAsync(existing.Url, existing.Password)));
    }

    internal static string? Validate(SaveObsConnectionRequest? request)
    {
        if (request is null) return "A request body is required.";

        var name = request.Name?.Trim() ?? string.Empty;
        var url = request.Url?.Trim() ?? string.Empty;
        if (name.Length == 0) return "Connection name is required.";
        if (name.Length > MaxNameLength) return $"Connection names are limited to {MaxNameLength} characters.";
        if (url.Length == 0) return "WebSocket URL is required.";
        if (url.Length > MaxUrlLength) return $"URLs are limited to {MaxUrlLength} characters.";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "ws" && uri.Scheme != "wss"))
        {
            return "WebSocket URL must start with ws:// or wss://.";
        }
        if (request.Password?.Length > MaxPasswordLength) return $"Passwords are limited to {MaxPasswordLength} characters.";
        return null;
    }

    private static ObsConnectionDto Map(OBSConnection c) => new(
        c.Id,
        c.Name,
        c.Url,
        !string.IsNullOrEmpty(c.Password),
        c.Enabled,
        c.IsConnected,
        c.LastConnected is { } last ? DateTime.SpecifyKind(last, DateTimeKind.Utc) : null,
        c.LastError);

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult NotFoundProblem() =>
        Problem(title: "Not found", detail: "That OBS connection no longer exists.", statusCode: StatusCodes.Status404NotFound);
}
