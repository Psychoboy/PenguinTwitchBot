namespace PenguinTwitchBot.Models.Api.V1;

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
    string? SetRank = null,
    CounterCommandOptionsDto? Command = null);

public sealed record CounterCommandOptionsDto(
    string CommandName,
    string? ResponseMessage,
    string MinimumRank = "Viewer",
    int UserCooldown = 5,
    int GlobalCooldown = 0,
    string? Group = null);

public sealed record LinkedCounterCommandDto(Guid Id, string CommandName, string MinimumRank, int UserCooldown);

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
