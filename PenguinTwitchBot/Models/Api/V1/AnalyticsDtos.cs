namespace PenguinTwitchBot.Models.Api.V1;

public sealed record AnalyticsItemCountDto(string Name, long Count, string? ImageUrl = null, string? DisplayName = null);

public sealed record AnalyticsDailyPointDto(string Day, long Count);

public sealed record AnalyticsCategoryDto(string Category, long Total, IReadOnlyList<AnalyticsItemCountDto> TopItems);

public sealed record AnalyticsUnusedGroupDto(string Label, IReadOnlyList<string> Items);

public sealed record AnalyticsSummaryDto(
    string Area,
    bool Enabled,
    string From,
    string To,
    IReadOnlyList<AnalyticsCategoryDto> Categories,
    IReadOnlyList<AnalyticsDailyPointDto> Daily,
    IReadOnlyList<AnalyticsItemCountDto> TopViewers,
    IReadOnlyList<AnalyticsUnusedGroupDto> Unused);

public sealed record AnalyticsViewerDto(string UserId, string DisplayName, string From, string To, IReadOnlyList<AnalyticsCategoryDto> Categories);

public sealed record AnalyticsSettingsDto(
    bool Commands,
    bool Emotes,
    bool Games,
    bool Actions,
    bool Fishing,
    bool PageViews,
    int RetentionDays);

public sealed record SaveAnalyticsSettingsRequest(
    bool Commands,
    bool Emotes,
    bool Games,
    bool Actions,
    bool Fishing,
    bool PageViews,
    int? RetentionDays);

public sealed record RecordPageViewRequest(string? Route);
