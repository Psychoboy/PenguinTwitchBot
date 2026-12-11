namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ReleaseDto(
    string TagName,
    string Version,
    string Title,
    string BodyHtml,
    DateTimeOffset? PublishedAt,
    string? HtmlUrl,
    bool IsPreRelease,
    bool IsCurrent,
    bool IsLatest);

public sealed record LogFileDto(string Name, long SizeBytes, DateTime LastWriteUtc);

public sealed record UpdateStatusDto(
    string CurrentVersion,
    string? CurrentRid,
    string? LatestVersion,
    bool IsUpToDate,
    bool CanUserInitiateUpdate,
    string? UpdateBlockedReason,
    bool HasRecoveryBundle,
    string? LatestRecoveryBundleName,
    bool IncludePreviewReleases,
    string? LatestReleaseNotesHtml,
    IReadOnlyList<ReleaseDto> Releases,
    LogFileDto? LatestLog);

public sealed record UpdateProgressDto(bool IsRunning, string? Message, int? Percent, ManualUpdateOutcome? LastOutcome);

public sealed record UpdateActionResultDto(bool Started, string Message);

public sealed record SaveUpdateChannelRequest(bool? IncludePreviewReleases);

public sealed record UpdaterLogEntryDto(DateTime? TimestampUtc, string Level, string Message);

public sealed record UpdaterRunDto(DateTime? StartedUtc, int WarningCount, int ErrorCount, IReadOnlyList<UpdaterLogEntryDto> Entries);

public sealed record UpdaterLogDto(DateTime? LastWriteUtc, IReadOnlyList<UpdaterRunDto> Runs);
