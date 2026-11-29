namespace PenguinTwitchBot.Bot.Common.Results;

public enum ErrorKind
{
    Validation,
    NotFound,
    PermissionDenied,
    Conflict,
    ExternalService,
    Unexpected
}

public sealed record AppError(
    string Code,
    string Message,
    ErrorKind Kind = ErrorKind.Validation,
    Exception? Exception = null);

[MustUseResult]
public readonly record struct Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public AppError? Error { get; }

    private Result(bool isSuccess, AppError? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Ok() => new(true, null);

    public static Result Fail(string message, ErrorKind kind = ErrorKind.Validation, string code = "error", Exception? exception = null) =>
        new(false, new AppError(code, message, kind, exception));

    public static Result Fail(AppError error) => new(false, error);
}

[MustUseResult]
public readonly record struct Result<T>
{
    private readonly T? _value;

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public AppError? Error { get; }

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"Cannot access Value on a failed Result: {Error?.Message}");

    private Result(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        _value = value;
        Error = error;
    }

    public static Result<T> Ok(T value) => new(true, value, null);

    public static Result<T> Fail(string message, ErrorKind kind = ErrorKind.Validation, string code = "error", Exception? exception = null) =>
        new(false, default, new AppError(code, message, kind, exception));

    public static Result<T> Fail(AppError error) => new(false, default, error);

    public bool TryGetValue(out T value)
    {
        value = _value!;
        return IsSuccess;
    }

    public Result ToResult() => IsSuccess
        ? Result.Ok()
        : Result.Fail(Error ?? new AppError("uninitialized", "Result was not initialized.", ErrorKind.Unexpected));
}
