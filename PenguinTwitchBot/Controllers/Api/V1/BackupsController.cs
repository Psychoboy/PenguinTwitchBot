using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Database.Bot.DatabaseTools;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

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

[ApiController]
[Route("api/v1/admin/backups")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed class BackupsController(
    IBackupTools backupTools,
    IDatabaseBackupAdmin backupAdmin,
    IBackupSettingsService backupSettings,
    ILogger<BackupsController> logger) : ControllerBase
{
    public const long MaxUploadBytes = 500L * 1024 * 1024;
    public const int MaxCountToKeep = 1000;
    public const int MaxDaysToKeep = 3650;
    public const int MaxChatHistoryMonths = 120;
    public const int DefaultCountToKeep = 15;
    public const int DefaultDaysToKeep = 15;
    public const int DefaultChatHistoryMonths = 12;
    private static readonly SemaphoreSlim BusyLock = new(1, 1);
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(BackupListDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BackupListDto>> GetBackups()
    {
        var directory = backupTools.BackupDirectory;
        var backups = await Task.Run(() => backupTools.GetBackupFiles(directory)
            .OrderByDescending(f => f.CreationTimeUtc)
            .Select(Map)
            .ToList());
        return Ok(new BackupListDto(backups, BusyLock.CurrentCount == 0));
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateBackup()
    {
        if (!await BusyLock.WaitAsync(0)) return BusyProblem();
        try
        {
            if (!await backupAdmin.BackupDatabase())
            {
                return Problem(title: "Backup failed", detail: "The database backup failed. Check the logs for details.", statusCode: StatusCodes.Status500InternalServerError);
            }
        }
        finally
        {
            BusyLock.Release();
        }
        return NoContent();
    }

    [HttpPost("upload")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(BackupFileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BackupFileDto>> UploadBackup(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequestProblem("Choose a backup archive to upload.");
        }

        var fileName = SanitizeUploadName(file.FileName);
        if (fileName is null)
        {
            return BadRequestProblem("Only .zip backup archives can be uploaded.");
        }

        var tempFile = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.zip");
        try
        {
            await using (var source = file.OpenReadStream())
            await using (var target = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write))
            {
                await source.CopyToAsync(target);
            }

            try
            {
                backupTools.ValidateBackupArchive(tempFile);
            }
            catch (Exception ex)
            {
                return BadRequestProblem($"The archive is not a valid backup: {ex.Message}");
            }

            string destination;
            await WriteLock.WaitAsync();
            try
            {
                var directory = backupTools.BackupDirectory;
                Directory.CreateDirectory(directory);
                destination = UniqueDestination(directory, fileName);
                System.IO.File.Move(tempFile, destination, overwrite: false);
            }
            finally
            {
                WriteLock.Release();
            }

            return Ok(Map(new FileInfo(destination)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Failed to store uploaded backup archive");
            return Problem(title: "Upload failed", detail: "The backup archive could not be saved.", statusCode: StatusCodes.Status500InternalServerError);
        }
        finally
        {
            TryDelete(tempFile);
        }
    }

    [HttpGet("{name}/download")]
    [Produces("application/zip")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult DownloadBackup(string name)
    {
        var path = ResolveBackupPath(backupTools.BackupDirectory, name);
        if (path is null) return NotFound();
        return PhysicalFile(path, "application/zip", Path.GetFileName(path));
    }

    [HttpPost("{name}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RestoreBackup(string name)
    {
        var path = ResolveBackupPath(backupTools.BackupDirectory, name);
        if (path is null)
        {
            return Problem(title: "Backup not found", detail: "That backup file no longer exists.", statusCode: StatusCodes.Status404NotFound);
        }
        if (TryReadManifest(path) is null)
        {
            return BadRequestProblem("This backup is in a legacy or unsupported format and can't be restored.");
        }

        if (!await BusyLock.WaitAsync(0)) return BusyProblem();
        try
        {
            await backupAdmin.RestoreDatabase(path);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to restore backup {BackupName}", name);
            return Problem(title: "Restore failed", detail: ex.Message, statusCode: StatusCodes.Status500InternalServerError);
        }
        finally
        {
            BusyLock.Release();
        }
        return NoContent();
    }

    [HttpGet("retention")]
    [ProducesResponseType(typeof(BackupRetentionDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BackupRetentionDto>> GetRetention() => Ok(await ReadRetention());

    [HttpPut("retention")]
    [ProducesResponseType(typeof(BackupRetentionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BackupRetentionDto>> SaveRetention([FromBody] SaveBackupRetentionRequest? request)
    {
        if (request?.CountToKeep is not { } count || request.DaysToKeep is not { } days || request.ChatHistoryMonths is not { } months)
        {
            return BadRequestProblem("All retention values are required.");
        }
        if (count is < 1 or > MaxCountToKeep)
        {
            return BadRequestProblem($"Max backups to keep must be between 1 and {MaxCountToKeep:N0}.");
        }
        if (days is < 1 or > MaxDaysToKeep)
        {
            return BadRequestProblem($"Max days to keep must be between 1 and {MaxDaysToKeep:N0}.");
        }
        if (months is < 0 or > MaxChatHistoryMonths)
        {
            return BadRequestProblem($"Chat history months must be between 0 and {MaxChatHistoryMonths}.");
        }

        await WriteLock.WaitAsync();
        try
        {
            await backupSettings.SetBackupCountToKeepAsync(count);
            await backupSettings.SetBackupDaysToKeepAsync(days);
            await backupSettings.SetBackupChatHistoryMonthsToKeepAsync(months);
        }
        finally
        {
            WriteLock.Release();
        }
        return Ok(await ReadRetention());
    }

    internal static string UniqueDestination(string directory, string fileName)
    {
        var destination = Path.Combine(directory, fileName);
        if (!System.IO.File.Exists(destination)) return destination;
        var stem = $"{Path.GetFileNameWithoutExtension(fileName)}_{DateTime.UtcNow:yyyyMMddHHmmss}";
        destination = Path.Combine(directory, $"{stem}.zip");
        for (var attempt = 2; System.IO.File.Exists(destination); attempt++)
        {
            destination = Path.Combine(directory, $"{stem}_{attempt}.zip");
        }
        return destination;
    }

    internal static string? SanitizeUploadName(string? rawName)
    {
        var name = Path.GetFileName((rawName ?? string.Empty).Replace('\\', '/'));
        if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return null;

        var invalid = Path.GetInvalidFileNameChars();
        var stem = new string(Path.GetFileNameWithoutExtension(name).Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim(' ', '.');
        if (stem.Length == 0) stem = "uploaded_backup";
        if (stem.Length > 150) stem = stem[..150];
        return stem + ".zip";
    }

    internal static string? ResolveBackupPath(string directory, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)
            || name != Path.GetFileName(name)
            || name.Contains('/') || name.Contains('\\')
            || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var root = Path.GetFullPath(directory);
        var full = Path.GetFullPath(Path.Combine(root, name));
        if (!string.Equals(Path.GetDirectoryName(full), root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.Ordinal))
        {
            return null;
        }
        return System.IO.File.Exists(full) ? full : null;
    }

    private BackupFileDto Map(FileInfo file)
    {
        var manifest = TryReadManifest(file.FullName);
        return new BackupFileDto(
            file.Name,
            DateTime.SpecifyKind(file.CreationTimeUtc, DateTimeKind.Utc),
            file.Exists ? file.Length : 0,
            manifest?.FormatVersion,
            string.IsNullOrWhiteSpace(manifest?.LatestMigrationId) ? null : manifest.LatestMigrationId,
            manifest?.Tables.Count,
            manifest?.Tables.Values.Sum(t => (long)t.RowCount),
            manifest is not null);
    }

    private BackupManifest? TryReadManifest(string path)
    {
        try
        {
            return backupTools.ReadBackupManifest(path);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<BackupRetentionDto> ReadRetention() => new(
        await backupSettings.GetBackupCountToKeepAsync(DefaultCountToKeep),
        await backupSettings.GetBackupDaysToKeepAsync(DefaultDaysToKeep),
        await backupSettings.GetBackupChatHistoryMonthsToKeepAsync(DefaultChatHistoryMonths));

    private static void TryDelete(string path)
    {
        try
        {
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        }
        catch (IOException)
        {
        }
    }

    private ObjectResult BusyProblem() =>
        Problem(title: "Backup operation in progress", detail: "Another backup or restore is already running. Try again when it finishes.", statusCode: StatusCodes.Status409Conflict);

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
