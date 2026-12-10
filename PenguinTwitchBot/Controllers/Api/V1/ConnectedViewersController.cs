using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Circuit;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record WebSessionDto(
    string SessionId,
    string Username,
    string UserId,
    string LastPage,
    DateTime LastSeenUtc,
    string? Ip);

public sealed record ExtensionSessionDto(
    string SessionKey,
    string? Username,
    bool HasProfile,
    bool IsIdentityShared,
    string ShortOpaqueId,
    string Role,
    string LastFeature,
    DateTime FirstSeenUtc,
    DateTime LastSeenUtc,
    string? Ip,
    long RequestCount);

public sealed record ConnectedViewersDto(IReadOnlyList<WebSessionDto> WebSessions, IReadOnlyList<ExtensionSessionDto> ExtensionSessions);

public sealed record RevokeSessionRequest(string? UserId);

[ApiController]
[Route("api/v1/connected-viewers")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Moderator")]
public sealed class ConnectedViewersController(
    ICircuitUserService circuitUserService,
    ITwitchExtensionTrackingService extensionTracking,
    ISessionRevocationService sessionRevocation) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ConnectedViewersDto), StatusCodes.Status200OK)]
    public ActionResult<ConnectedViewersDto> Get()
    {
        var canViewIps = User.IsInRole("Streamer") || User.IsInRole("Editor");
        var web = circuitUserService.Circuits.Values
            .OrderByDescending(c => c.LastSeen)
            .Select(c => new WebSessionDto(
                c.CircuitId,
                c.UserName,
                c.UserId,
                string.IsNullOrWhiteSpace(c.LastPage) ? "/" : c.LastPage,
                DateTime.SpecifyKind(c.LastSeen, DateTimeKind.Utc),
                canViewIps ? c.UserIp : null))
            .ToList();

        var extension = extensionTracking.GetActiveSessions()
            .OrderByDescending(s => s.LastSeenUtc)
            .Select(s =>
            {
                var hasProfile = s.IsIdentityShared
                    && !string.IsNullOrWhiteSpace(s.Username)
                    && !string.Equals(s.Username, s.UserId, StringComparison.OrdinalIgnoreCase);
                return new ExtensionSessionDto(
                    s.SessionKey,
                    s.IsIdentityShared ? s.Username : null,
                    hasProfile,
                    s.IsIdentityShared,
                    s.ShortOpaqueId,
                    string.IsNullOrWhiteSpace(s.Role) ? "viewer" : s.Role,
                    string.IsNullOrWhiteSpace(s.LastFeature) ? "unknown" : s.LastFeature,
                    DateTime.SpecifyKind(s.FirstSeenUtc, DateTimeKind.Utc),
                    DateTime.SpecifyKind(s.LastSeenUtc, DateTimeKind.Utc),
                    !canViewIps || string.IsNullOrWhiteSpace(s.UserIp) ? null : s.UserIp,
                    s.RequestCount);
            })
            .ToList();

        return Ok(new ConnectedViewersDto(web, extension));
    }

    [HttpPost("revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke([FromBody] RevokeSessionRequest? request)
    {
        var userId = request?.UserId?.Trim();
        if (string.IsNullOrEmpty(userId))
        {
            return Problem(title: "Invalid request", detail: "A user id is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!circuitUserService.Circuits.Values.Any(c => c.UserId == userId))
        {
            return Problem(
                title: "Not connected",
                detail: "That user is no longer connected. Refresh the list and try again.",
                statusCode: StatusCodes.Status404NotFound);
        }

        await sessionRevocation.RevokeAsync(userId);
        return NoContent();
    }
}
