using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Queues;
using PenguinTwitchBot.Database.Bot.Models.Timers;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record TimerGroupAdminDto(
    Guid Id,
    string Name,
    bool Active,
    bool Repeat,
    bool OnlineOnly,
    int IntervalMinimumSeconds,
    int IntervalMaximumSeconds,
    int MinimumMessages,
    bool Shuffle,
    DateTime LastRunUtc,
    DateTime NextRunUtc);

public sealed record TimerGroupActionDto(
    Guid Id,
    string Name,
    string? Group,
    bool Enabled,
    int SubActionCount);

public sealed record SaveTimerGroupRequest(
    string Name,
    bool Active,
    bool Repeat,
    bool OnlineOnly,
    int IntervalMinimumSeconds,
    int IntervalMaximumSeconds,
    int MinimumMessages,
    bool Shuffle);

public sealed record CounterAdminDto(
    Guid Id,
    string CounterName,
    string? DisplayName,
    int Amount,
    int InitialValue,
    int Step,
    int? Min,
    int? Max,
    string IncrementRank = "Moderator",
    string DecrementRank = "Moderator",
    string ResetRank = "Moderator",
    string SetRank = "Moderator");

public sealed record SaveCounterRequest(
    string CounterName,
    string? DisplayName,
    int Amount,
    int InitialValue,
    int Step,
    int? Min,
    int? Max,
    string? IncrementRank = null,
    string? DecrementRank = null,
    string? ResetRank = null,
    string? SetRank = null);

public sealed record AdjustCounterRequest(int Delta);

public sealed record GlobalVariableDto(Guid Id, string Name, string Value);
public sealed record SaveGlobalVariableRequest(string Name, string Value);

public sealed record QueueAdminDto(
    Guid Id,
    string Name,
    bool IsBlocking,
    bool Enabled,
    int MaxConcurrentActions,
    int QueuedCount,
    int RunningCount,
    long CompletedCount);

public sealed record SaveQueueRequest(
    string Name,
    bool IsBlocking,
    bool Enabled,
    int MaxConcurrentActions);

public sealed record ActionHistoryLogDto(
    Guid Id,
    Guid? ActionId,
    string ActionName,
    string QueueName,
    string State,
    string? ErrorMessage,
    DateTime EnqueuedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    double? DurationMs = null,
    int SubActionCount = 0,
    int VariablesBeforeCount = 0,
    int VariablesAfterCount = 0,
    Guid? ParentActionLogId = null,
    int ChildActionCount = 0);

public sealed record SubActionExecutionLogDto(
    string SubActionType,
    string? Description,
    DateTime StartedAtUtc,
    DateTime? CompletedAtUtc,
    bool IsSuccess,
    string? ErrorMessage,
    IReadOnlyList<string> Messages,
    int Depth,
    Guid? ChildActionLogId,
    double? DurationMs,
    string? ChildActionName = null,
    string? ChildActionState = null);

public sealed record ActionHistoryDetailDto(
    Guid Id,
    Guid? ActionId,
    string ActionName,
    string QueueName,
    string State,
    string? ErrorMessage,
    DateTime EnqueuedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    double? WaitTimeMs,
    double? ExecutionTimeMs,
    double? TotalTimeMs,
    Guid? ParentActionLogId,
    IReadOnlyList<Guid> ChildActionLogIds,
    IReadOnlyDictionary<string, string> VariablesBefore,
    IReadOnlyDictionary<string, string>? VariablesAfter,
    IReadOnlyList<SubActionExecutionLogDto> SubActionLogs,
    string? ParentActionName = null);

public sealed record ActionHistoryResponseDto(
    int TotalCount,
    int MaxLogs,
    IReadOnlyList<ActionHistoryLogDto> Items);

[ApiController]
[Route("api/v1/admin/action-resources")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ActionResourcesController(
    IAutoTimers autoTimers,
    ICounterService counterService,
    IServiceScopeFactory scopeFactory,
    IQueueManager queueManager) : ControllerBase
{
    // --- Timers ---
    [HttpGet("timers")]
    public async Task<ActionResult<IReadOnlyList<TimerGroupAdminDto>>> GetTimers()
    {
        var groups = await autoTimers.GetTimerGroupsAsync();
        return Ok(groups.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new TimerGroupAdminDto(
                g.Id, g.Name, g.Active, g.Repeat, g.OnlineOnly,
                g.IntervalMinimumSeconds, g.IntervalMaximumSeconds, g.MinimumMessages,
                g.Shuffle,
                DateTime.SpecifyKind(g.LastRun, DateTimeKind.Utc),
                DateTime.SpecifyKind(g.NextRun, DateTimeKind.Utc)))
            .ToList());
    }

    [HttpPost("timers")]
    public async Task<ActionResult<TimerGroupAdminDto>> CreateTimer([FromBody] SaveTimerGroupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Timer group name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var minSeconds = Math.Max(10, request.IntervalMinimumSeconds);
        var entity = new TimerGroup
        {
            Name = request.Name.Trim(),
            Active = request.Active,
            Repeat = request.Repeat,
            OnlineOnly = request.OnlineOnly,
            IntervalMinimumSeconds = minSeconds,
            IntervalMaximumSeconds = Math.Max(minSeconds, request.IntervalMaximumSeconds),
            MinimumMessages = Math.Max(0, request.MinimumMessages),
            Shuffle = request.Shuffle
        };
        await autoTimers.AddTimerGroup(entity);
        return StatusCode(StatusCodes.Status201Created, new TimerGroupAdminDto(
            entity.Id, entity.Name, entity.Active, entity.Repeat, entity.OnlineOnly,
            entity.IntervalMinimumSeconds, entity.IntervalMaximumSeconds, entity.MinimumMessages,
            entity.Shuffle, DateTime.SpecifyKind(entity.LastRun, DateTimeKind.Utc), DateTime.SpecifyKind(entity.NextRun, DateTimeKind.Utc)));
    }

    [HttpPut("timers/{id:guid}")]
    public async Task<IActionResult> UpdateTimer(Guid id, [FromBody] SaveTimerGroupRequest request)
    {
        var existing = await autoTimers.GetTimerGroupAsync(id);
        if (existing == null) return NotFound();

        var oldName = existing.Name;
        existing.Name = request.Name.Trim();
        existing.Active = request.Active;
        existing.Repeat = request.Repeat;
        existing.OnlineOnly = request.OnlineOnly;
        existing.IntervalMinimumSeconds = Math.Max(10, request.IntervalMinimumSeconds);
        existing.IntervalMaximumSeconds = Math.Max(existing.IntervalMinimumSeconds, request.IntervalMaximumSeconds);
        existing.MinimumMessages = Math.Max(0, request.MinimumMessages);
        existing.Shuffle = request.Shuffle;

        await autoTimers.UpdateTimerGroup(existing);
        if (!string.Equals(oldName, existing.Name, StringComparison.OrdinalIgnoreCase))
        {
            await autoTimers.UpdateTimerGroup(existing, oldName, existing.Name);
        }
        return NoContent();
    }

    [HttpPost("timers/{id:guid}/run")]
    public async Task<IActionResult> RunTimer(Guid id)
    {
        var existing = await autoTimers.GetTimerGroupAsync(id);
        if (existing == null) return NotFound();
        await autoTimers.RunGroup(existing, overrideCheck: true);
        return NoContent();
    }

    [HttpGet("timers/{id:guid}/actions")]
    public async Task<ActionResult<IReadOnlyList<TimerGroupActionDto>>> GetTimerActions(Guid id)
    {
        var existing = await autoTimers.GetTimerGroupAsync(id);
        if (existing == null) return NotFound();
        var actions = await autoTimers.GetActionsForTimerGroup(id);
        return Ok(actions
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(a => new TimerGroupActionDto(a.Id, a.Name, a.Group, a.Enabled, a.SubActions?.Count ?? 0))
            .ToList());
    }

    [HttpPost("timers/{id:guid}/actions/{actionId:guid}")]
    public async Task<IActionResult> AddActionToTimer(Guid id, Guid actionId)
    {
        var existing = await autoTimers.GetTimerGroupAsync(id);
        if (existing == null) return NotFound();
        await autoTimers.AddActionToTimerGroup(id, actionId);
        return NoContent();
    }

    [HttpDelete("timers/{id:guid}/actions/{actionId:guid}")]
    public async Task<IActionResult> RemoveActionFromTimer(Guid id, Guid actionId)
    {
        var existing = await autoTimers.GetTimerGroupAsync(id);
        if (existing == null) return NotFound();
        await autoTimers.RemoveActionFromTimerGroup(id, actionId);
        return NoContent();
    }

    [HttpDelete("timers/{id:guid}")]
    public async Task<IActionResult> DeleteTimer(Guid id)
    {
        var existing = await autoTimers.GetTimerGroupAsync(id);
        if (existing == null) return NotFound();
        await autoTimers.DeleteTimerGroup(existing);
        return NoContent();
    }

    // --- Counters ---
    [HttpGet("counters")]
    public async Task<ActionResult<IReadOnlyList<CounterAdminDto>>> GetCounters()
    {
        var list = await counterService.GetAllCountersAsync();
        return Ok(list.OrderBy(c => c.CounterName, StringComparer.OrdinalIgnoreCase)
            .Select(ToCounterDto)
            .ToList());
    }

    [HttpPost("counters")]
    public async Task<ActionResult<CounterAdminDto>> CreateCounter([FromBody] SaveCounterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CounterName))
        {
            return Problem(title: "Name required", detail: "Counter name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var entity = new Counter
        {
            CounterName = request.CounterName.Trim(),
            DisplayName = request.DisplayName?.Trim(),
            Amount = request.Amount,
            InitialValue = request.InitialValue,
            Step = Math.Max(1, request.Step),
            Min = request.Min,
            Max = request.Max
        };
        ApplyCounterRanks(entity, request);
        var created = await counterService.CreateCounterAsync(entity);

        return StatusCode(StatusCodes.Status201Created, ToCounterDto(created));
    }

    [HttpPut("counters/{id:guid}")]
    public async Task<IActionResult> UpdateCounter(Guid id, [FromBody] SaveCounterRequest request)
    {
        var existing = await counterService.GetCounterByIdAsync(id);
        if (existing == null) return NotFound();

        existing.CounterName = request.CounterName.Trim();
        existing.DisplayName = request.DisplayName?.Trim();
        existing.Amount = request.Amount;
        existing.InitialValue = request.InitialValue;
        existing.Step = Math.Max(1, request.Step);
        existing.Min = request.Min;
        existing.Max = request.Max;
        ApplyCounterRanks(existing, request);

        await counterService.UpdateCounterAsync(existing);
        return NoContent();
    }

    [HttpPost("counters/{id:guid}/adjust")]
    public async Task<ActionResult<CounterAdminDto>> AdjustCounter(Guid id, [FromBody] AdjustCounterRequest request)
    {
        var existing = await counterService.GetCounterByIdAsync(id);
        if (existing == null) return NotFound();

        var nextVal = existing.Amount + request.Delta;
        if (existing.Min.HasValue) nextVal = Math.Max(existing.Min.Value, nextVal);
        if (existing.Max.HasValue) nextVal = Math.Min(existing.Max.Value, nextVal);
        existing.Amount = nextVal;
        await counterService.UpdateCounterAsync(existing);
        return Ok(ToCounterDto(existing));
    }

    private static CounterAdminDto ToCounterDto(Counter c) => new(
        c.Id, c.CounterName, c.DisplayName, c.Amount, c.InitialValue, c.Step, c.Min, c.Max,
        c.IncrementRank.ToString(), c.DecrementRank.ToString(), c.ResetRank.ToString(), c.SetRank.ToString());

    private static void ApplyCounterRanks(Counter target, SaveCounterRequest request)
    {
        if (Enum.TryParse<Rank>(request.IncrementRank, true, out var inc)) target.IncrementRank = inc;
        if (Enum.TryParse<Rank>(request.DecrementRank, true, out var dec)) target.DecrementRank = dec;
        if (Enum.TryParse<Rank>(request.ResetRank, true, out var rst)) target.ResetRank = rst;
        if (Enum.TryParse<Rank>(request.SetRank, true, out var set)) target.SetRank = set;
    }

    [HttpDelete("counters/{id:guid}")]
    public async Task<IActionResult> DeleteCounter(Guid id)
    {
        var deleted = await counterService.DeleteCounterAsync(id);
        return deleted ? NoContent() : NotFound();
    }

    // --- Global Variables ---
    [HttpGet("variables")]
    public async Task<ActionResult<IReadOnlyList<GlobalVariableDto>>> GetVariables()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var vars = await uow.GlobalVariables.GetAllAsync();
        return Ok(vars.OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .Select(v => new GlobalVariableDto(v.Id, v.Name, v.Value))
            .ToList());
    }

    [HttpPost("variables")]
    public async Task<ActionResult<GlobalVariableDto>> CreateVariable([FromBody] SaveGlobalVariableRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Variable name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var entity = new GlobalVariable { Name = request.Name.Trim(), Value = request.Value ?? string.Empty };
        await uow.GlobalVariables.AddAsync(entity);
        await uow.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, new GlobalVariableDto(entity.Id, entity.Name, entity.Value));
    }

    [HttpPut("variables/{id:guid}")]
    public async Task<IActionResult> UpdateVariable(Guid id, [FromBody] SaveGlobalVariableRequest request)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var existing = await uow.GlobalVariables.GetByIdAsync(id);
        if (existing == null) return NotFound();

        existing.Name = request.Name.Trim();
        existing.Value = request.Value ?? string.Empty;
        uow.GlobalVariables.Update(existing);
        await uow.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("variables/{id:guid}")]
    public async Task<IActionResult> DeleteVariable(Guid id)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var existing = await uow.GlobalVariables.GetByIdAsync(id);
        if (existing == null) return NotFound();
        uow.GlobalVariables.Remove(existing);
        await uow.SaveChangesAsync();
        return NoContent();
    }

    // --- Queues ---
    [HttpGet("queues")]
    public async Task<ActionResult<IReadOnlyList<QueueAdminDto>>> GetQueues()
    {
        var queues = await queueManager.GetAllQueuesAsync();
        var stats = await queueManager.GetAllQueueStatisticsAsync();
        var queuesByName = queues.ToDictionary(q => q.Name, StringComparer.OrdinalIgnoreCase);

        var items = new List<QueueAdminDto>();
        foreach (var st in stats)
        {
            queuesByName.TryGetValue(st.QueueName, out var cfg);
            items.Add(new QueueAdminDto(
                cfg?.Id ?? Guid.Empty,
                st.QueueName,
                st.IsBlocking,
                st.IsEnabled,
                st.MaxConcurrentActions,
                st.PendingActions,
                st.CurrentlyExecuting,
                st.CompletedActions));
        }

        // Also include any DB-configured queue not yet present in live stats
        var seenNames = new HashSet<string>(items.Select(i => i.Name), StringComparer.OrdinalIgnoreCase);
        foreach (var q in queues)
        {
            if (seenNames.Add(q.Name))
            {
                items.Add(new QueueAdminDto(
                    q.Id, q.Name, q.IsBlocking, q.Enabled, q.MaxConcurrentActions, 0, 0, 0));
            }
        }

        return Ok(items
            .OrderBy(i => i.Name.Equals("Default", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList());
    }

    [HttpPost("queues")]
    public async Task<ActionResult<QueueAdminDto>> CreateQueue([FromBody] SaveQueueRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(title: "Name required", detail: "Queue name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var created = await queueManager.CreateQueueAsync(new QueueConfiguration
        {
            Name = request.Name.Trim(),
            IsBlocking = request.IsBlocking,
            Enabled = request.Enabled,
            MaxConcurrentActions = Math.Clamp(request.MaxConcurrentActions, 1, 500)
        });
        return StatusCode(StatusCodes.Status201Created, new QueueAdminDto(
            created.Id, created.Name, created.IsBlocking, created.Enabled, created.MaxConcurrentActions, 0, 0, 0));
    }

    [HttpPut("queues/{name}")]
    public async Task<IActionResult> UpdateQueue(string name, [FromBody] SaveQueueRequest request)
    {
        var queues = await queueManager.GetAllQueuesAsync();
        var existing = queues.FirstOrDefault(q => q.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (existing == null) return NotFound();

        existing.IsBlocking = request.IsBlocking;
        existing.Enabled = request.Enabled;
        existing.MaxConcurrentActions = Math.Clamp(request.MaxConcurrentActions, 1, 500);
        await queueManager.UpdateQueueAsync(existing);
        return NoContent();
    }

    [HttpPost("queues/{name}/clear")]
    public async Task<IActionResult> ClearQueue(string name)
    {
        await queueManager.ClearQueueAsync(name);
        return NoContent();
    }

    [HttpDelete("queues/{name}")]
    public async Task<IActionResult> DeleteQueue(string name)
    {
        await queueManager.DeleteQueueAsync(name);
        return NoContent();
    }

    // --- Action History ---
    [HttpGet("history")]
    public ActionResult<ActionHistoryResponseDto> GetHistory([FromQuery] int limit = 200)
    {
        var logger = queueManager.ExecutionLogger;
        var total = logger.GetLogCount();
        var max = logger.MaxLogCount();
        var items = logger.GetRecentLogs(Math.Clamp(limit, 1, 1000))
            .Select(l => new ActionHistoryLogDto(
                l.Id,
                l.ActionId,
                l.ActionName,
                l.QueueName,
                l.State.ToString(),
                l.ErrorMessage,
                DateTime.SpecifyKind(l.EnqueuedAt, DateTimeKind.Utc),
                l.StartedAt.HasValue ? DateTime.SpecifyKind(l.StartedAt.Value, DateTimeKind.Utc) : null,
                l.CompletedAt.HasValue ? DateTime.SpecifyKind(l.CompletedAt.Value, DateTimeKind.Utc) : null,
                l.TotalTime?.TotalMilliseconds ?? l.ExecutionDuration?.TotalMilliseconds,
                l.SubActionLogs?.Count ?? 0,
                l.VariablesBefore?.Count ?? 0,
                l.VariablesAfter?.Count ?? 0,
                l.ParentActionLogId,
                l.ChildActionLogIds?.Count ?? 0))
            .ToList();

        return Ok(new ActionHistoryResponseDto(total, max, items));
    }

    [HttpGet("history/{id:guid}")]
    public ActionResult<ActionHistoryDetailDto> GetHistoryDetail(Guid id)
    {
        var logger = queueManager.ExecutionLogger;
        var log = logger.GetLogById(id);
        if (log == null) return NotFound();

        var parentLog = log.ParentActionLogId.HasValue
            ? logger.GetLogById(log.ParentActionLogId.Value)
            : null;
        var subActionSnapshot = logger.GetSubActionLogsSnapshot(log.Id);

        return Ok(new ActionHistoryDetailDto(
            log.Id,
            log.ActionId,
            log.ActionName,
            log.QueueName,
            log.State.ToString(),
            log.ErrorMessage,
            DateTime.SpecifyKind(log.EnqueuedAt, DateTimeKind.Utc),
            log.StartedAt.HasValue ? DateTime.SpecifyKind(log.StartedAt.Value, DateTimeKind.Utc) : null,
            log.CompletedAt.HasValue ? DateTime.SpecifyKind(log.CompletedAt.Value, DateTimeKind.Utc) : null,
            log.WaitTime?.TotalMilliseconds,
            log.ExecutionDuration?.TotalMilliseconds,
            log.TotalTime?.TotalMilliseconds,
            log.ParentActionLogId,
            log.ChildActionLogIds?.ToList() ?? [],
            log.VariablesBefore ?? new Dictionary<string, string>(),
            log.VariablesAfter,
            subActionSnapshot.Select(s =>
            {
                var childLog = s.ChildActionLogId.HasValue ? logger.GetLogById(s.ChildActionLogId.Value) : null;
                return new SubActionExecutionLogDto(
                    s.SubActionType,
                    s.Description,
                    DateTime.SpecifyKind(s.StartedAt, DateTimeKind.Utc),
                    s.CompletedAt.HasValue ? DateTime.SpecifyKind(s.CompletedAt.Value, DateTimeKind.Utc) : null,
                    s.IsSuccess,
                    s.ErrorMessage,
                    s.Messages?.ToList() ?? [],
                    s.Depth,
                    s.ChildActionLogId,
                    s.Duration?.TotalMilliseconds,
                    childLog?.ActionName,
                    childLog?.State.ToString());
            }).ToList(),
            parentLog?.ActionName));
    }

    [HttpDelete("history")]
    public IActionResult ClearHistory()
    {
        queueManager.ExecutionLogger.Clear();
        return NoContent();
    }
}
