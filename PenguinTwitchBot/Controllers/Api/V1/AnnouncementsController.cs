using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/announcements")]
[Produces("application/json")]
public sealed class AnnouncementsController(
    AnnouncementService announcementService,
    IThemePreferenceResolver themePreferenceResolver) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AnnouncementsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AnnouncementsResponseDto>> GetActiveAnnouncements()
    {
        var all = await announcementService.GetAnnouncementsAsync();
        var dismissed = await announcementService.GetDismissalsAsync(User);
        var now = DateTime.Now;

        var visible = all
            .Where(a => a.IsVisible(now) && !dismissed.Contains(a.Revision))
            .Select(a => new AnnouncementDto(
                Id: a.Id,
                Revision: a.Revision,
                Message: a.Message,
                MessageHtml: GitHubMarkdownRenderer.RenderToHtml(a.Message, safe: true),
                Severity: a.Severity.ToString(),
                StartDate: a.StartDate,
                EndDate: a.EndDate))
            .ToList();

        var userId = themePreferenceResolver.GetUserId(User);
        var browserScope = string.IsNullOrWhiteSpace(userId) ? "anonymous" : userId;

        return Ok(new AnnouncementsResponseDto(visible, browserScope));
    }

    [HttpPost("{revision:guid}/dismiss")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DismissAnnouncement(Guid revision)
    {
        await announcementService.DismissAsync(User, revision);
        return NoContent();
    }
}
