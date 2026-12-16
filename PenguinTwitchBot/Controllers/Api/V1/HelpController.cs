using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/help")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor, Moderator")]
public sealed class HelpController(IHelpContentService helpContent) : ControllerBase
{
    internal const string FallbackIcon = "HelpOutline";
    private const int MaxTopicIdLength = 64;

    private static readonly Lazy<MarkdownGuideDto> MarkdownGuide = new(() => new MarkdownGuideDto(
        MarkdownGuideCatalog.Title,
        MarkdownGuideCatalog.Icon,
        MarkdownGuideCatalog.Sections
            .Select(s => new MarkdownGuideSectionDto(
                s.Title,
                s.Icon,
                s.Intro,
                s.Examples.Select(e => new MarkdownGuideExampleDto(e.Title, e.Description, e.Markdown, GitHubMarkdownRenderer.RenderToHtml(e.Markdown))).ToList()))
            .ToList()));

    [HttpGet("markdown-guide")]
    [ProducesResponseType(typeof(MarkdownGuideDto), StatusCodes.Status200OK)]
    public ActionResult<MarkdownGuideDto> GetMarkdownGuide() => Ok(MarkdownGuide.Value);

    [HttpGet("{topicId}")]
    [ProducesResponseType(typeof(HelpTopicDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HelpTopicDto>> GetTopic(string topicId)
    {
        var topic = topicId.Length <= MaxTopicIdLength ? await helpContent.GetTopicAsync(topicId) : null;
        if (topic is null)
        {
            return Problem(title: "Help topic not found", detail: $"No help topic named '{topicId}' exists.", statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(new HelpTopicDto(
            topic.Id,
            topic.Title,
            IconName(topic.Icon),
            topic.Tabs.Select(t => new HelpTabDto(t.Title, IconName(t.Icon), GitHubMarkdownRenderer.RenderToHtml(t.Markdown), t.Docs ?? $"reference/features/{Path.ChangeExtension(t.File, null)}")).ToList()));
    }

    internal static string IconName(string? name) =>
        name is not null && (MaterialIconData.Material("Filled").ContainsKey(name) || MaterialIconData.Custom("Brands").ContainsKey(name))
            ? name
            : FallbackIcon;
}
