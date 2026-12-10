using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record PersistedFollowerDto(
    Guid Id,
    string Username,
    string DisplayName,
    DateTime? FollowDateUtc,
    Guid? ViewerId,
    DateTime? LastSeenUtc,
    bool IsSub,
    bool IsVip,
    bool IsMod,
    bool IsBroadcaster);

public sealed record FollowerSyncResultDto(
    int TotalTwitchFollowers,
    int AddedCount,
    int UpdatedCount,
    int ExistingCount,
    int TotalPersistedFollowers,
    int RemovedCount,
    bool RemovedUnfollowed,
    DateTime CompletedAtUtc);

public sealed record FollowerSyncProgressDto(int FetchedCount, int TotalExpected);

public sealed record FollowerSyncStatusDto(
    bool IsRunning,
    bool CanCancel,
    bool StartedHere,
    bool? RemovesUnfollowed,
    FollowerSyncProgressDto? Progress,
    FollowerSyncResultDto? LastResult,
    string? LastError);

public sealed record PersistedFollowersPageDto(
    IReadOnlyList<PersistedFollowerDto> Items,
    int TotalCount,
    int PersistedCount,
    int Page,
    int PageSize);

public sealed record FollowerLookupSettingDto(bool CheckLocalTableFirst);

public sealed record FollowerScheduleDto(bool Enabled, int IntervalDays, bool RemoveUnfollowed, DateTime? LastScheduledRunUtc, DateTime? NextScheduledRunUtc);

public sealed record SaveFollowerScheduleRequest(bool Enabled, int IntervalDays, bool RemoveUnfollowed);

public sealed record StartFollowerSyncRequest(bool RemoveUnfollowed);

[ApiController]
[Route("api/v1/admin/followers")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FollowerSyncController(IFollowTracker followTracker, IFollowerSyncRunner syncRunner) : ControllerBase
{
    public const int MaxPageSize = 100;
    public const int MinIntervalDays = 1;
    public const int MaxIntervalDays = 365;
    private static readonly SemaphoreSlim WriteLock = new(1, 1);
    private static readonly HashSet<string> SortKeys = new(StringComparer.OrdinalIgnoreCase) { "username", "followdate" };

    [HttpGet]
    [ProducesResponseType(typeof(PersistedFollowersPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PersistedFollowersPageDto>> GetPage(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? search = null,
        [FromQuery] string sortBy = "followdate",
        [FromQuery] bool descending = true,
        CancellationToken cancellationToken = default)
    {
        if (!SortKeys.Contains(sortBy)) return BadRequestProblem("Sort must be username or followdate.");

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var result = await followTracker.GetPersistedFollowersPageAsync(
            page - 1,
            pageSize,
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            sortBy.ToLowerInvariant(),
            descending,
            cancellationToken);
        var persisted = await followTracker.GetPersistedFollowerCountAsync(cancellationToken);

        return Ok(new PersistedFollowersPageDto(
            result.Items.Select(Map).ToList(),
            result.TotalCount,
            persisted,
            page,
            pageSize));
    }

    [HttpGet("sync")]
    [ProducesResponseType(typeof(FollowerSyncStatusDto), StatusCodes.Status200OK)]
    public ActionResult<FollowerSyncStatusDto> GetSyncStatus() => Ok(SyncStatus());

    [HttpPost("sync")]
    [ProducesResponseType(typeof(FollowerSyncStatusDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<FollowerSyncStatusDto> StartSync([FromBody] StartFollowerSyncRequest? request)
    {
        if (!syncRunner.TryStart(request?.RemoveUnfollowed ?? false))
        {
            return Problem(title: "Sync in progress", detail: "A follower sync is already running.", statusCode: StatusCodes.Status409Conflict);
        }
        return Accepted(SyncStatus());
    }

    [HttpPost("sync/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult CancelSync()
    {
        if (!syncRunner.Cancel())
        {
            return Problem(
                title: "Nothing to cancel",
                detail: "There is no follower sync started from this page to cancel.",
                statusCode: StatusCodes.Status409Conflict);
        }
        return NoContent();
    }

    [HttpGet("lookup-setting")]
    [ProducesResponseType(typeof(FollowerLookupSettingDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FollowerLookupSettingDto>> GetLookupSetting(CancellationToken cancellationToken) =>
        Ok(new FollowerLookupSettingDto(await followTracker.GetCheckLocalTableFirstAsync(cancellationToken)));

    [HttpPut("lookup-setting")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveLookupSetting([FromBody] FollowerLookupSettingDto? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");

        await WriteLock.WaitAsync();
        try
        {
            await followTracker.SetCheckLocalTableFirstAsync(request.CheckLocalTableFirst);
        }
        finally
        {
            WriteLock.Release();
        }
        return NoContent();
    }

    [HttpGet("schedule")]
    [ProducesResponseType(typeof(FollowerScheduleDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FollowerScheduleDto>> GetSchedule(CancellationToken cancellationToken) =>
        Ok(MapSchedule(await followTracker.GetScheduleConfigAsync(cancellationToken)));

    [HttpPut("schedule")]
    [ProducesResponseType(typeof(FollowerScheduleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FollowerScheduleDto>> SaveSchedule([FromBody] SaveFollowerScheduleRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        if (request.IntervalDays is < MinIntervalDays or > MaxIntervalDays)
        {
            return BadRequestProblem($"The interval must be between {MinIntervalDays} and {MaxIntervalDays} days.");
        }

        await WriteLock.WaitAsync();
        try
        {
            var current = await followTracker.GetScheduleConfigAsync();
            var lastRun = current.LastScheduledRunUtc;
            if (request.Enabled && !lastRun.HasValue)
            {
                lastRun = DateTime.UtcNow;
            }

            var updated = new FollowerSyncScheduleConfig(request.Enabled, request.IntervalDays, request.RemoveUnfollowed, lastRun);
            await followTracker.SaveScheduleConfigAsync(updated);
            return Ok(MapSchedule(updated));
        }
        finally
        {
            WriteLock.Release();
        }
    }

    private FollowerSyncStatusDto SyncStatus()
    {
        // Read the running state first: the tracker publishes its result before clearing the flag.
        var isRunning = syncRunner.IsRunning;
        var canCancel = syncRunner.CanCancel;
        var removes = syncRunner.RunningRemovesUnfollowed;
        var progress = syncRunner.Progress;
        var lastError = syncRunner.LastError;
        var last = followTracker.LastSyncResult;
        return new FollowerSyncStatusDto(
            isRunning,
            canCancel,
            removes.HasValue,
            removes,
            progress is null ? null : new FollowerSyncProgressDto(progress.FetchedCount, progress.TotalExpected),
            last is null
                ? null
                : new FollowerSyncResultDto(
                    last.TotalTwitchFollowers,
                    last.AddedCount,
                    last.UpdatedCount,
                    last.ExistingCount,
                    last.TotalPersistedFollowers,
                    last.RemovedCount,
                    last.RemovedUnfollowed,
                    AsUtc(last.CompletedAtUtc)),
            lastError);
    }

    private static FollowerScheduleDto MapSchedule(FollowerSyncScheduleConfig config)
    {
        var last = config.LastScheduledRunUtc is { } value ? AsUtc(value) : (DateTime?)null;
        return new FollowerScheduleDto(
            config.Enabled,
            config.IntervalDays,
            config.RemoveUnfollowed,
            last,
            config.Enabled && last.HasValue ? last.Value.AddDays(config.IntervalDays) : null);
    }

    private static PersistedFollowerDto Map(PersistedFollowerListItem f) => new(
        f.FollowerId,
        f.Username,
        string.IsNullOrWhiteSpace(f.DisplayName) ? f.Username : f.DisplayName,
        f.FollowDate == DateTime.MinValue ? null : AsUtc(f.FollowDate),
        f.ViewerId,
        f.LastSeen is { } seen ? AsUtc(seen) : null,
        f.IsSub,
        f.IsVip,
        f.IsMod,
        f.IsBroadcaster);

    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
