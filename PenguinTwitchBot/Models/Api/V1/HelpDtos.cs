namespace PenguinTwitchBot.Models.Api.V1;

/// <param name="DocsPath">The same page on the documentation site, relative to its root.</param>
public sealed record HelpTabDto(string Title, string Icon, string Html, string DocsPath);

public sealed record HelpTopicDto(string Id, string Title, string Icon, IReadOnlyList<HelpTabDto> Tabs);

public sealed record MarkdownGuideExampleDto(string Title, string? Description, string Markdown, string Html);

public sealed record MarkdownGuideSectionDto(string Title, string Icon, string Intro, IReadOnlyList<MarkdownGuideExampleDto> Examples);

public sealed record MarkdownGuideDto(string Title, string Icon, IReadOnlyList<MarkdownGuideSectionDto> Sections);
