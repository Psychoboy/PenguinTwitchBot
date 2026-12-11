using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MudBlazor;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record HelpTabDto(string Title, string Icon, string Html);

public sealed record HelpTopicDto(string Id, string Title, string Icon, IReadOnlyList<HelpTabDto> Tabs);

public sealed record MarkdownGuideExampleDto(string Title, string? Description, string Markdown, string Html);

public sealed record MarkdownGuideSectionDto(string Title, string Icon, string Intro, IReadOnlyList<MarkdownGuideExampleDto> Examples);

public sealed record MarkdownGuideDto(string Title, string Icon, IReadOnlyList<MarkdownGuideSectionDto> Sections);

[ApiController]
[Route("api/v1/help")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor, Moderator")]
public sealed class HelpController(IHelpContentService helpContent) : ControllerBase
{
    internal const string FallbackIcon = "HelpOutline";
    private const int MaxTopicIdLength = 64;

    private static readonly Lazy<IReadOnlyDictionary<string, string>> IconNamesBySvg = new(BuildIconNames);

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
            topic.Tabs.Select(t => new HelpTabDto(t.Title, IconName(t.Icon), GitHubMarkdownRenderer.RenderToHtml(t.Markdown))).ToList()));
    }

    internal static string IconName(string? svg) =>
        svg is not null && IconNamesBySvg.Value.TryGetValue(svg, out var name) ? name : FallbackIcon;

    private static IReadOnlyDictionary<string, string> BuildIconNames()
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var type in new[] { typeof(Icons.Material.Filled), typeof(Icons.Custom.Brands) })
        {
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.GetValue(null) is string svg) names.TryAdd(svg, field.Name);
            }
        }
        return names;
    }
}
