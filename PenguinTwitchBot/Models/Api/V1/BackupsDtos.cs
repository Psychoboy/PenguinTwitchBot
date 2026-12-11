namespace PenguinTwitchBot.Models.Api.V1;

public sealed record BackupFileDto(
    string Name,
    DateTime CreatedAtUtc,
    long SizeBytes,
    int? FormatVersion,
    string? LatestMigrationId,
    int? TableCount,
    long? TotalRows,
    bool CanRestore);

public sealed record BackupListDto(IReadOnlyList<BackupFileDto> Backups, bool IsBusy);

public sealed record BackupRetentionDto(int CountToKeep, int DaysToKeep, int ChatHistoryMonths);

public sealed record SaveBackupRetentionRequest(int? CountToKeep, int? DaysToKeep, int? ChatHistoryMonths);
