namespace PenguinTwitchBot.Bot.Common.Results;

public enum CommandOutcome
{
    NoOp = 0,
    Succeeded,
    SkippedCooldown,
    Failed
}

[MustUseResult]
public readonly record struct CommandResult
{
    public CommandOutcome Outcome { get; }
    public bool ShouldApplyCooldown { get; }
    public string? Message { get; }

    public bool IsSuccess => Outcome == CommandOutcome.Succeeded;
    public bool IsFailure => Outcome == CommandOutcome.Failed;

    private CommandResult(CommandOutcome outcome, bool shouldApplyCooldown, string? message = null)
    {
        Outcome = outcome;
        ShouldApplyCooldown = shouldApplyCooldown;
        Message = message;
    }

    public static CommandResult Ok(string? message = null) =>
        new(CommandOutcome.Succeeded, shouldApplyCooldown: true, message);

    public static CommandResult SkipCooldown(string? reason = null) =>
        new(CommandOutcome.SkippedCooldown, shouldApplyCooldown: false, reason);

    public static CommandResult Fail(string message, bool applyCooldown = false) =>
        new(CommandOutcome.Failed, shouldApplyCooldown: applyCooldown, message);

    public static CommandResult NoOp() =>
        new(CommandOutcome.NoOp, shouldApplyCooldown: false);

    public static CommandResult FromResult(Result result, bool applyCooldownOnFailure = false) =>
        result.IsSuccess
            ? Ok()
            : Fail(result.Error?.Message ?? "Command failed.", applyCooldownOnFailure);

    public static CommandResult FromResult<T>(Result<T> result, bool applyCooldownOnFailure = false) =>
        result.IsSuccess
            ? Ok()
            : Fail(result.Error?.Message ?? "Command failed.", applyCooldownOnFailure);
}
