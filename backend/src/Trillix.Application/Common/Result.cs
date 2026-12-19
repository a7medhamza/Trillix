namespace Trillix.Application.Common;

public enum ResultStatus { Ok, NotFound, Conflict, Invalid }

/// <summary>Outcome of a use case. The API layer maps it to an HTTP response.</summary>
public class Result
{
    protected Result(ResultStatus status, string? error)
    {
        Status = status;
        Error = error;
    }

    public ResultStatus Status { get; }
    public string? Error { get; }

    public static Result Ok() => new(ResultStatus.Ok, null);
    public static Result NotFound() => new(ResultStatus.NotFound, null);
    public static Result Conflict(string error) => new(ResultStatus.Conflict, error);
    public static Result Invalid(string error) => new(ResultStatus.Invalid, error);
}

public sealed class Result<T> : Result
{
    private Result(ResultStatus status, T? value, string? error) : base(status, error) => Value = value;

    public T? Value { get; }

    public static Result<T> Ok(T value) => new(ResultStatus.Ok, value, null);
    public static new Result<T> NotFound() => new(ResultStatus.NotFound, default, null);
    public static new Result<T> Conflict(string error) => new(ResultStatus.Conflict, default, error);
    public static new Result<T> Invalid(string error) => new(ResultStatus.Invalid, default, error);

    /// <summary>Carries a failure (not found, conflict, invalid) over to a result that would have held a value.</summary>
    public static Result<T> Fail(Result failure) => new(failure.Status, default, failure.Error);
}
