namespace PenguinTwitchBot.Models.Api.V1;

public sealed record StreamTimerItemDto(
    string Name,
    bool IsRunning,
    string Direction,
    double CurrentSeconds,
    string FormattedTime,
    DateTime? TargetUtc);

public sealed record StreamTimersStateDto(
    IReadOnlyList<string> TimerNames,
    StreamTimerItemDto Selected);

public sealed record CreateStreamTimerRequest(string Name);

public sealed record ConfigureStreamTimerRequest(string Direction, string StartingTime);

public sealed record StartStreamTimerRequest(string Direction);

public sealed record CountDownToRequest(DateTimeOffset Target);

public sealed record AdjustStreamTimerRequest(string? Amount = null, double? Seconds = null);
