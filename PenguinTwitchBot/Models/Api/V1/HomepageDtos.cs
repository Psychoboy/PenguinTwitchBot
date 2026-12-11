namespace PenguinTwitchBot.Models.Api.V1;

public sealed record HomepageCounterItemDto(
    string CounterType,
    string CounterName,
    string? CustomLabel);

public sealed record HomepageWidgetDto(
    Guid Id,
    string Type,
    string? Title,
    int? SongLimit,
    int? Months,
    string? SubscriberMetricMode,
    IReadOnlyList<HomepageCounterItemDto> Counters);

public sealed record HomepageWidgetDefinitionDto(
    string Type,
    string DisplayName,
    string Description,
    bool SupportsTitle,
    bool SupportsSongLimit,
    bool SupportsMonths,
    bool StreamerOnly);

public sealed record HomepageLayoutResponseDto(
    IReadOnlyList<HomepageWidgetDto> Widgets,
    string Revision,
    IReadOnlyList<HomepageWidgetDefinitionDto> Catalog);

public sealed record UpdateHomepageLayoutRequest(
    IReadOnlyList<HomepageWidgetDto>? Widgets,
    string? ExpectedRevision);

public sealed record ResetHomepageLayoutRequest(string? ExpectedRevision);

public sealed record HomepageCounterValueDto(
    string CounterType,
    string CounterName,
    string Label,
    int Value);

public sealed record HomepageCountersResponseDto(
    IReadOnlyList<HomepageCounterValueDto> Items,
    string CurrentGame);

public sealed record AdjustHomepageCounterRequest(
    string? CounterType,
    string? CounterName,
    string? Operation);

public sealed record AdjustHomepageCounterResponseDto(int Value, string CurrentGame);

public sealed record HomepageScheduledStreamDto(string Title, DateTime Start, DateTime End);

public sealed record HomepageSendMessageRequest(string? Message, string? SendAs, bool SourceOnly);
