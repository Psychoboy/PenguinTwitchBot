using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Shoutout;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/auto-shoutouts/settings")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ShoutoutSettingsController(IShoutoutSettingsService settingsService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ShoutoutSettingsStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ShoutoutSettingsStateDto>> Get() =>
        Ok(new ShoutoutSettingsStateDto(await settingsService.GetAsync(), ClipTheme.BuiltIn));

    [HttpPut]
    [ProducesResponseType(typeof(ShoutoutSettings), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ShoutoutSettings>> Update([FromBody] ShoutoutSettings? request)
    {
        var error = request is null ? "Shoutout settings are required." : request.Validate();
        if (request is null || error is not null)
        {
            return Problem(title: "Invalid request", detail: error, statusCode: StatusCodes.Status400BadRequest);
        }

        var settings = request with
        {
            DefaultMessage = request.DefaultMessage.Trim(),
            UnknownGameText = request.UnknownGameText.Trim(),
            Themes = request.Themes?.Select(x => x with { Name = x.Name.Trim(), CaptionText = x.CaptionText.Trim() }).ToList(),
        };
        await settingsService.SaveAsync(settings);
        return Ok(settings);
    }
}
