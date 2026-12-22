namespace PenguinTwitchBot.Models.Api.V1;

public sealed record AppGeneralSettingsDto(
    string ApplicationTitle,
    string DefaultApplicationTitle,
    string WeatherDefaultLocation,
    string StarCitizenReferralUrl,
    string DefaultStarCitizenReferralUrl);

public sealed record SaveApplicationTitleRequest(string? ApplicationTitle);

public sealed record SaveWeatherLocationRequest(string? Location);

public sealed record SaveSupportLinksRequest(string? StarCitizenReferralUrl);

public sealed record AppRetentionDto(int ChatHistoryMonths, int IpLogMonths, int TtsMaxAgeHours, int ClipsMaxAgeDays, int UsageAnalyticsDays);

public sealed record SaveAppRetentionRequest(int? ChatHistoryMonths, int? IpLogMonths, int? TtsMaxAgeHours, int? ClipsMaxAgeDays, int? UsageAnalyticsDays = null);

public sealed record FeatureServiceDto(
    string Key,
    string DisplayName,
    string? Description,
    bool IsCore,
    bool IsEnabled,
    bool IsRunning);

public sealed record SetFeatureEnabledRequest(bool? Enabled);

public sealed record ScheduledJobDto(
    string Name,
    string Label,
    string? Note,
    bool Enabled,
    string Cron,
    string DefaultCron,
    bool SupportsRunOnStartup,
    bool RunOnStartup,
    bool IsCore);

public sealed record SaveScheduledJobRequest(string? Name, bool Enabled, string? Cron, bool RunOnStartup);

public sealed record SaveScheduledJobsRequest(IReadOnlyList<SaveScheduledJobRequest>? Jobs);

public sealed record EmoteRefreshResultDto(int Count);
