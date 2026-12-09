namespace PenguinTwitchBot.Models.Api.V1;

public sealed record AnnouncementDto(
    Guid Id,
    Guid Revision,
    string Message,
    string MessageHtml,
    string Severity,
    DateTime? StartDate,
    DateTime? EndDate);

public sealed record AnnouncementsResponseDto(
    IReadOnlyList<AnnouncementDto> Items,
    string BrowserScope);

public sealed record AudioCommandDto(
    string Command,
    string Category,
    string Description,
    string? AudioUrl,
    string Rank,
    int Cost,
    int UserCooldown,
    int GlobalCooldown);

public sealed record AudioCommandsResponseDto(
    IReadOnlyList<AudioCommandDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<string> Categories);

public sealed record QuoteDto(
    Guid Id,
    int Number,
    string Quote,
    string Game,
    string CreatedBy,
    DateTime CreatedOn);

public sealed record QuotesResponseDto(
    IReadOnlyList<QuoteDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    bool FeatureEnabled);

public sealed record LeaderboardPointTypeDto(
    Guid Id,
    string Name);

public sealed record LeaderboardWidgetDto(
    Guid Id,
    string Type,
    string? Title,
    Guid? PointTypeId);

public sealed record LeaderboardWidgetDefinitionDto(
    string Type,
    string DisplayName,
    string Description,
    bool SupportsTitle,
    bool SupportsPointType);

public sealed record LeaderboardsLayoutResponseDto(
    IReadOnlyList<LeaderboardWidgetDto> Widgets,
    IReadOnlyList<LeaderboardPointTypeDto> PointTypes,
    IReadOnlyList<LeaderboardWidgetDefinitionDto> Catalog);

public sealed record UpdateLeaderboardsLayoutRequest(
    IReadOnlyList<LeaderboardWidgetDto> Widgets);

public sealed record LeaderboardEntryDto(
    int Rank,
    string Name,
    long Amount,
    string DisplayAmount);

public sealed record LeaderboardEntriesResponseDto(
    IReadOnlyList<LeaderboardEntryDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record SubscriberLeaderboardEntryDto(
    int Rank,
    string DisplayName,
    string? Tier,
    int TotalMonths,
    int ConsecutiveMonths);

public sealed record SubscriberLeaderboardResponseDto(
    IReadOnlyList<SubscriberLeaderboardEntryDto> Items,
    string Metric);
