namespace PenguinTwitchBot.Models.Api.V1;

public sealed record QuickSearchItemDto(
    string Title,
    string Href,
    string Category,
    string ResultType,
    string? Subtitle);

public sealed record QuickSearchResponseDto(
    IReadOnlyList<QuickSearchItemDto> Results);
