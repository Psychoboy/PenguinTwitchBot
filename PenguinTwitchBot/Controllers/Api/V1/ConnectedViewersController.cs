using PenguinTwitchBot.Services;
using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Services.WebSessions;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/connected-viewers")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Moderator")]
public sealed class ConnectedViewersController(
    ICircuitUserService circuitUserService,
    ITwitchExtensionTrackingService extensionTracking,
    ISessionRevocationService sessionRevocation,
    IViewerFeature viewerFeature,
    IKnownBots knownBots,
    IDisplayNameResolver? displayNameResolver = null) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ConnectedViewersDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConnectedViewersDto>> Get()
    {
        var canViewIps = User.IsInRole("Streamer") || User.IsInRole("Editor");
        var circuits = circuitUserService.Circuits.Values.OrderByDescending(c => c.LastSeen).ToList();
        var sessions = extensionTracking.GetActiveSessions().OrderByDescending(s => s.LastSeenUtc).ToList();
        var names = displayNameResolver == null
            ? new Dictionary<string, string>()
            : await displayNameResolver.ByUserIdsAsync(circuits.Select(c => c.UserId)
                .Concat(sessions.Where(s => s.IsIdentityShared).Select(s => s.UserId)));

        var web = circuits
            .Select(c => new WebSessionDto(
                c.CircuitId,
                c.UserName,
                c.UserId,
                string.IsNullOrWhiteSpace(c.LastPage) ? "/" : c.LastPage,
                DateTime.SpecifyKind(c.LastSeen, DateTimeKind.Utc),
                canViewIps ? c.UserIp : null,
                names.Get(c.UserId, c.UserName)))
            .ToList();

        var extension = sessions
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
                    s.RequestCount,
                    s.IsIdentityShared ? names.Get(s.UserId, s.Username) : null);
            })
            .ToList();

        return Ok(new ConnectedViewersDto(web, extension));
    }

    [HttpPost("revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke([FromBody] RevokeSessionRequest? request)
    {
        var userId = request?.UserId?.Trim();
        if (string.IsNullOrEmpty(userId))
        {
            return Problem(title: "Invalid request", detail: "A user id is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var connectedNames = circuitUserService.Circuits.Values.Where(c => c.UserId == userId).Select(c => c.UserName).ToList();
        var viewer = await viewerFeature.GetViewerByUserId(userId);
        if (connectedNames.Count == 0 && viewer == null)
        {
            return Problem(
                title: "Unknown user",
                detail: "No viewer with that user id was found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var targetIsStreamer = connectedNames.Append(viewer?.Username)
            .Any(name => !string.IsNullOrWhiteSpace(name) && knownBots.IsStreamerOrBot(name));
        if (targetIsStreamer && !User.IsInRole("Streamer"))
        {
            return Problem(
                title: "Not allowed",
                detail: "Only the Streamer can sign out the Streamer.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        await sessionRevocation.RevokeAsync(userId);
        return NoContent();
    }
}
