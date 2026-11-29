using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Common.Results;

public enum SubActionOutcome
{
    Completed,
    Break,
    UserFacingFailure,
    Failure
}

[MustUseResult]
public readonly record struct SubActionResult
{
    private readonly object[]? _args;

    public SubActionOutcome Outcome { get; }
    public string? Message { get; }
    public SubActionType? SubAction { get; }
    public object[] Args => _args ?? [];
    public Exception? Exception { get; }

    public bool IsCompleted => Outcome == SubActionOutcome.Completed;
    public bool IsBreak => Outcome == SubActionOutcome.Break;
    public bool IsUserFacingFailure => Outcome == SubActionOutcome.UserFacingFailure;
    public bool IsFailure => Outcome is SubActionOutcome.Failure or SubActionOutcome.UserFacingFailure;
    public bool ShouldStopAction => Outcome != SubActionOutcome.Completed;

    private SubActionResult(
        SubActionOutcome outcome,
        string? message = null,
        SubActionType? subAction = null,
        object[]? args = null,
        Exception? exception = null)
    {
        Outcome = outcome;
        Message = message;
        SubAction = subAction;
        _args = args;
        Exception = exception;
    }

    public static SubActionResult Completed() => new(SubActionOutcome.Completed);

    public static SubActionResult Break(string? reason = null) => new(SubActionOutcome.Break, reason);

    public static SubActionResult UserFacingFailure(SubActionType? subAction, string message) =>
        new(SubActionOutcome.UserFacingFailure, message, subAction, []);

    public static SubActionResult UserFacingFailure(SubActionType? subAction, string message, params object[] args) =>
        new(SubActionOutcome.UserFacingFailure, SafeFormat(message, args), subAction, args);

    public static SubActionResult Failure(SubActionType? subAction, string message, Exception? exception = null) =>
        new(SubActionOutcome.Failure, message, subAction, [], exception);

    public static SubActionResult Failure(SubActionType? subAction, string message, params object[] args) =>
        new(SubActionOutcome.Failure, SafeFormat(message, args), subAction, args);

    public static SubActionResult Failure(SubActionType? subAction, Exception exception, string message, params object[] args) =>
        new(SubActionOutcome.Failure, SafeFormat(message, args), subAction, args, exception);

    private static string SafeFormat(string message, object[]? args)
    {
        if (args == null || args.Length == 0)
            return message;

        try
        {
            return string.Format(message, args);
        }
        catch
        {
            return $"{message} [Args: {string.Join(", ", args)}]";
        }
    }
}
