using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record MarkdownPreviewRequest(
    string? Markdown,
    bool Safe = false,
    Guid? PointTypeId = null,
    int? PointsPerEntry = null);

public sealed record MarkdownPreviewResponse(string Html);

[ApiController]
[Route("api/v1/markdown")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class MarkdownController(IPointsSystem pointsSystem) : ControllerBase
{
    [HttpPost("preview")]
    [ProducesResponseType(typeof(MarkdownPreviewResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<MarkdownPreviewResponse>> Preview([FromBody] MarkdownPreviewRequest request)
    {
        var source = request.Markdown ?? string.Empty;
        if (request.PointTypeId.HasValue)
        {
            var pointTypes = await pointsSystem.GetPointTypes();
            var pt = pointTypes.FirstOrDefault(p => p.Id == request.PointTypeId.Value);
            source = PassivePointsTemplateReplacer.ReplaceVariables(
                source,
                pt,
                Math.Max(1, request.PointsPerEntry ?? 1));
        }

        var html = GitHubMarkdownRenderer.RenderToHtml(source, safe: request.Safe);
        return Ok(new MarkdownPreviewResponse(html));
    }
}
