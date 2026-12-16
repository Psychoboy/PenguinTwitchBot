using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/getting-started")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed class GettingStartedController(
    IGettingStartedService gettingStarted,
    IOverlaySecurityService overlaySecurity,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GettingStartedDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GettingStartedDto>> Get() => Ok(await BuildAsync());

    [HttpPut("dismissed")]
    [ProducesResponseType(typeof(GettingStartedDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GettingStartedDto>> SetDismissed([FromBody] SetGettingStartedDismissedRequest request)
    {
        await gettingStarted.SetDismissedAsync(request.Dismissed);
        return Ok(await BuildAsync());
    }

    [HttpPost("overlay")]
    [ProducesResponseType(typeof(GettingStartedDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GettingStartedDto>> CreateStarterOverlay()
    {
        await gettingStarted.EnsureStarterOverlayAsync();
        return Ok(await BuildAsync());
    }

    private async Task<GettingStartedDto> BuildAsync()
    {
        var status = await gettingStarted.GetStatusAsync();
        return new GettingStartedDto(
            status.StreamerConnected,
            status.BotTested,
            status.BotIsModerator,
            status.HasAction,
            status.OverlayConnected,
            status.HasIntegration,
            status.OverlayLayoutName,
            status.OverlayLayoutName == null ? null : await overlaySecurity.GetOverlayKeyAsync(),
            configuration["botName"],
            configuration["broadcaster"],
            status.Completed,
            status.Dismissed);
    }
}
