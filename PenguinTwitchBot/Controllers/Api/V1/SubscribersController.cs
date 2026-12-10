using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record SubscriberDto(
    Guid Id,
    string UserId,
    string Username,
    string DisplayName,
    bool IsActive,
    string Tier,
    bool IsGift,
    string? GifterName,
    int TotalMonths,
    int ConsecutiveMonths,
    DateTime? LastSubUtc,
    DateTime? EndedAtUtc,
    Guid? ViewerId);

public sealed record SubscriberSyncResultDto(
    int TotalTwitchSubscribers,
    int SubPoints,
    int AddedCount,
    int UpdatedCount,
    int MarkedPastCount,
    DateTime CompletedAtUtc);

public sealed record SubscriberSyncStatusDto(bool IsRunning, bool CanCancel, SubscriberSyncResultDto? LastResult, string? LastError);

public sealed record SubscribersPageDto(
    IReadOnlyList<SubscriberDto> Items,
    int TotalCount,
    int CurrentCount,
    int PastCount,
    int Page,
    int PageSize,
    SubscriberSyncStatusDto Sync);

public sealed record UpdateSubscriberMonthsRequest(int TotalMonths, int ConsecutiveMonths);

[ApiController]
[Route("api/v1/subscribers")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class SubscribersController(
    ISubscriptionTracker subscriptionTracker,
    ISubscriberSyncRunner syncRunner) : ControllerBase
{
    public const int MaxPageSize = 100;
    public const int MaxMonths = 1000;
    private static readonly HashSet<string> SortKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "username", "tier", "totalmonths", "consecutivemonths", "lastsub",
    };

    [HttpGet]
    [ProducesResponseType(typeof(SubscribersPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SubscribersPageDto>> GetPage(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string filter = "current",
        [FromQuery] string? search = null,
        [FromQuery] string sortBy = "totalmonths",
        [FromQuery] bool descending = true,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<SubscriberFilter>(filter, ignoreCase: true, out var parsedFilter) || !Enum.IsDefined(parsedFilter))
        {
            return BadRequestProblem("Filter must be current, past, or all.");
        }

        if (!SortKeys.Contains(sortBy))
        {
            return BadRequestProblem($"Sort must be one of: {string.Join(", ", SortKeys)}.");
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var result = await subscriptionTracker.GetSubscribersPageAsync(
            page - 1,
            pageSize,
            parsedFilter,
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            sortBy.ToLowerInvariant(),
            descending,
            cancellationToken);

        return Ok(new SubscribersPageDto(
            result.Items.Select(MapSubscriber).ToList(),
            result.TotalCount,
            result.CurrentCount,
            result.PastCount,
            page,
            pageSize,
            SyncStatus()));
    }

    [HttpGet("sync")]
    [ProducesResponseType(typeof(SubscriberSyncStatusDto), StatusCodes.Status200OK)]
    public ActionResult<SubscriberSyncStatusDto> GetSyncStatus() => Ok(SyncStatus());

    [HttpPost("sync")]
    [ProducesResponseType(typeof(SubscriberSyncStatusDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<SubscriberSyncStatusDto> StartSync()
    {
        if (!syncRunner.TryStart())
        {
            return Problem(title: "Sync in progress", detail: "A subscriber sync is already running.", statusCode: StatusCodes.Status409Conflict);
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
                detail: "There is no subscriber sync started from this page to cancel.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return NoContent();
    }

    [HttpPut("{id:guid}/months")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMonths(Guid id, [FromBody] UpdateSubscriberMonthsRequest? request)
    {
        if (request is null)
        {
            return BadRequestProblem("A request body is required.");
        }

        if (request.TotalMonths is < 0 or > MaxMonths || request.ConsecutiveMonths is < 0 or > MaxMonths)
        {
            return BadRequestProblem($"Months must be between 0 and {MaxMonths}.");
        }

        try
        {
            await subscriptionTracker.UpdateSubscriberMonthsAsync(id, request.TotalMonths, request.ConsecutiveMonths);
            return NoContent();
        }
        catch (InvalidOperationException)
        {
            return Problem(title: "Not found", detail: "That subscriber record no longer exists.", statusCode: StatusCodes.Status404NotFound);
        }
    }

    private SubscriberSyncStatusDto SyncStatus()
    {
        // Read the running state first: the tracker publishes its result before clearing the flag.
        var isRunning = syncRunner.IsRunning;
        var canCancel = syncRunner.CanCancel;
        var lastError = syncRunner.LastError;
        var last = subscriptionTracker.LastSyncResult;
        return new SubscriberSyncStatusDto(
            isRunning,
            canCancel,
            last is null
                ? null
                : new SubscriberSyncResultDto(
                    last.TotalTwitchSubscribers,
                    last.SubPoints,
                    last.AddedCount,
                    last.UpdatedCount,
                    last.MarkedPastCount,
                    DateTime.SpecifyKind(last.CompletedAtUtc, DateTimeKind.Utc)),
            lastError);
    }

    private static SubscriberDto MapSubscriber(SubscriberListItem s) => new(
        s.Id,
        s.UserId,
        s.Username,
        string.IsNullOrWhiteSpace(s.DisplayName) ? s.Username : s.DisplayName,
        s.IsActive,
        s.Tier,
        s.IsGift,
        s.GifterName,
        s.TotalMonths,
        s.ConsecutiveMonths,
        s.LastSub == DateTime.MinValue ? null : DateTime.SpecifyKind(s.LastSub, DateTimeKind.Utc),
        s.EndedAtUtc is null ? null : DateTime.SpecifyKind(s.EndedAtUtc.Value, DateTimeKind.Utc),
        s.ViewerId);

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
