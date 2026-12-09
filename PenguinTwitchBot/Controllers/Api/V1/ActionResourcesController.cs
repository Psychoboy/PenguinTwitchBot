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
    int? Max);

public sealed record SaveCounterRequest(
    string CounterName,
    string? DisplayName,
    int Amount,
    int InitialValue,
    int Step,
    int? Min,
    int? Max);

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
    DateTime? CompletedAtUtc);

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
            .Select(c => new CounterAdminDto(c.Id, c.CounterName, c.DisplayName, c.Amount, c.InitialValue, c.Step, c.Min, c.Max))
            .ToList());
    }

    [HttpPost("counters")]
    public async Task<ActionResult<CounterAdminDto>> CreateCounter([FromBody] SaveCounterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CounterName))
        {
            return Problem(title: "Name required", detail: "Counter name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var created = await counterService.CreateCounterAsync(new Counter
        {
            CounterName = request.CounterName.Trim(),
            DisplayName = request.DisplayName?.Trim(),
            Amount = request.Amount,
            InitialValue = request.InitialValue,
            Step = Math.Max(1, request.Step),
            Min = request.Min,
            Max = request.Max
        });

        return StatusCode(StatusCodes.Status201Created, new CounterAdminDto(
            created.Id, created.CounterName, created.DisplayName, created.Amount,
            created.InitialValue, created.Step, created.Min, created.Max));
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
        return Ok(new CounterAdminDto(existing.Id, existing.CounterName, existing.DisplayName, existing.Amount, existing.InitialValue, existing.Step, existing.Min, existing.Max));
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
        var statsByName = stats.ToDictionary(s => s.QueueName, StringComparer.OrdinalIgnoreCase);

        return Ok(queues.OrderBy(q => q.Name, StringComparer.OrdinalIgnoreCase)
            .Select(q =>
            {
                statsByName.TryGetValue(q.Name, out var st);
                return new QueueAdminDto(
                    q.Id, q.Name, q.IsBlocking, q.Enabled, q.MaxConcurrentActions,
                    st?.PendingActions ?? 0, st?.CurrentlyExecuting ?? 0, st?.CompletedActions ?? 0);
            })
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
        var items = logger.GetRecentLogs(Math.Clamp(limit, 1, 500))
            .Select(l => new ActionHistoryLogDto(
                l.Id,
                l.ActionId,
                l.ActionName,
                l.QueueName,
                l.State.ToString(),
                l.ErrorMessage,
                DateTime.SpecifyKind(l.EnqueuedAt, DateTimeKind.Utc),
                l.StartedAt.HasValue ? DateTime.SpecifyKind(l.StartedAt.Value, DateTimeKind.Utc) : null,
                l.CompletedAt.HasValue ? DateTime.SpecifyKind(l.CompletedAt.Value, DateTimeKind.Utc) : null))
            .ToList();

        return Ok(new ActionHistoryResponseDto(total, max, items));
    }

    [HttpDelete("history")]
    public IActionResult ClearHistory()
    {
        queueManager.ExecutionLogger.Clear();
        return NoContent();
    }
}
