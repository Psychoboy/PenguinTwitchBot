namespace PenguinTwitchBot.Models.Api.V1;

public sealed record MarkdownPreviewRequest(
    string? Markdown,
    bool Safe = false,
    Guid? PointTypeId = null,
    int? PointsPerEntry = null);

public sealed record MarkdownPreviewResponse(string Html);
