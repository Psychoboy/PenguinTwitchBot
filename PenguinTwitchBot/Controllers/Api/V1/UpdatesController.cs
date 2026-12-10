using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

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

[ApiController]
[Route("api/v1/admin/updates")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class UpdatesController(
    IVersionCheckService versionCheckService,
    IUpdateChannelSettingsService updateChannelSettings,
    IManualUpdateRunner updateRunner,
    ILogger<UpdatesController> logger) : ControllerBase
{
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    internal static string LogsDirectory => Path.Combine(AppContext.BaseDirectory, "Logs");

    [HttpGet]
    [ProducesResponseType(typeof(UpdateStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UpdateStatusDto>> GetStatus() => Ok(await BuildStatus());

    [HttpPost("check")]
    [ProducesResponseType(typeof(UpdateStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<UpdateStatusDto>> CheckForUpdates()
    {
        if (!await versionCheckService.RefreshNowAsync(CancellationToken.None))
        {
            return Problem(title: "Update check failed", detail: "Unable to refresh release information right now.", statusCode: StatusCodes.Status502BadGateway);
        }
        return Ok(await BuildStatus());
    }

    [HttpPut("channel")]
    [ProducesResponseType(typeof(UpdateStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UpdateStatusDto>> SaveChannel([FromBody] SaveUpdateChannelRequest? request)
    {
        if (request?.IncludePreviewReleases is not { } includePreview)
        {
            return Problem(title: "Invalid request", detail: "includePreviewReleases is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        await WriteLock.WaitAsync();
        try
        {
            await versionCheckService.SetIncludePreviewReleasesAsync(includePreview, CancellationToken.None);
        }
        finally
        {
            WriteLock.Release();
        }
        return Ok(await BuildStatus());
    }

    [HttpGet("progress")]
    [ProducesResponseType(typeof(UpdateProgressDto), StatusCodes.Status200OK)]
    public ActionResult<UpdateProgressDto> GetProgress() => Ok(BuildProgress());

    [HttpPost("start")]
    [ProducesResponseType(typeof(UpdateProgressDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<UpdateProgressDto> StartUpdate()
    {
        if (!versionCheckService.CanUserInitiateUpdate)
        {
            return ConflictProblem("Update unavailable", versionCheckService.UpdateBlockedReason ?? "Update cannot be started right now.");
        }
        if (!updateRunner.TryStart())
        {
            return ConflictProblem("Update in progress", "An update is already running.");
        }
        return Accepted(BuildProgress());
    }

    [HttpPost("recovery/restore")]
    [ProducesResponseType(typeof(UpdateActionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UpdateActionResultDto>> RestoreLatestRecovery()
    {
        if (updateRunner.IsRunning)
        {
            return ConflictProblem("Update in progress", "Wait for the running update to finish before restoring a recovery bundle.");
        }
        if (!versionCheckService.HasRecoveryBundle)
        {
            return ConflictProblem("No recovery bundle", "There is no recovery bundle to restore.");
        }

        var result = await versionCheckService.StartRestoreLatestRecoveryAsync(CancellationToken.None);
        if (!result.Started)
        {
            return ConflictProblem("Recovery restore did not start", result.Message);
        }
        return Ok(new UpdateActionResultDto(true, result.Message));
    }

    [HttpGet("logs/latest")]
    [Produces("text/plain")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult DownloadLatestLog()
    {
        var latest = FindLatestLog(LogsDirectory);
        if (latest is null) return NotFound();

        try
        {
            var stream = new FileStream(latest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024, useAsync: true);
            return File(stream, "text/plain", latest.Name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Failed to open log file {LogFile}", latest.FullName);
            return NotFound();
        }
    }

    internal static FileInfo? FindLatestLog(string logsDirectory)
    {
        if (!Directory.Exists(logsDirectory)) return null;
        return new DirectoryInfo(logsDirectory)
            .GetFiles("all_*.log", SearchOption.TopDirectoryOnly)
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault();
    }

    private async Task<UpdateStatusDto> BuildStatus()
    {
        bool includePreview;
        try
        {
            includePreview = await updateChannelSettings.GetIncludePreviewReleasesAsync(defaultValue: false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read update channel setting");
            includePreview = versionCheckService.IncludePreviewReleases;
        }

        var current = versionCheckService.CurrentVersion;
        var latest = versionCheckService.LatestVersion;
        var releases = versionCheckService.AvailableReleases
            .Select(r => new ReleaseDto(
                r.TagName,
                r.Version,
                r.Title,
                GitHubMarkdownRenderer.RenderToHtml(r.Body, safe: true),
                r.PublishedAt,
                r.HtmlUrl,
                r.IsPreRelease,
                string.Equals(r.Version, current, StringComparison.OrdinalIgnoreCase),
                string.Equals(r.Version, latest, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var latestLog = FindLatestLog(LogsDirectory);
        return new UpdateStatusDto(
            current,
            versionCheckService.CurrentRid,
            latest,
            versionCheckService.IsUpToDate,
            versionCheckService.CanUserInitiateUpdate,
            versionCheckService.UpdateBlockedReason,
            versionCheckService.HasRecoveryBundle,
            versionCheckService.LatestRecoveryBundleName,
            includePreview,
            string.IsNullOrWhiteSpace(versionCheckService.LatestReleaseNotes)
                ? null
                : GitHubMarkdownRenderer.RenderToHtml(versionCheckService.LatestReleaseNotes, safe: true),
            releases,
            latestLog is null ? null : new LogFileDto(latestLog.Name, latestLog.Length, latestLog.LastWriteTimeUtc));
    }

    private UpdateProgressDto BuildProgress()
    {
        var progress = updateRunner.Progress;
        return new UpdateProgressDto(updateRunner.IsRunning, progress?.Message, progress?.Percent, updateRunner.LastOutcome);
    }

    private ObjectResult ConflictProblem(string title, string detail) =>
        Problem(title: title, detail: detail, statusCode: StatusCodes.Status409Conflict);
}
