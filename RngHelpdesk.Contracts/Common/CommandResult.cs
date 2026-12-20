namespace RngHelpdesk.Contracts.Common;

public class CommandResult
{
    public bool Success => Status == ResultStatus.Success;

    public ResultStatus Status { get; }
    public string? Error { get; }

    protected CommandResult(ResultStatus status, string? error)
    {
        Status = status;
        Error = error;
    }

    public static CommandResult Ok()
        => new(ResultStatus.Success, null);

    public static CommandResult Fail(string error)
        => new(ResultStatus.Failure, error);

    public static CommandResult NotFound(string? error)
        => new(ResultStatus.NotFound, error);

    public static CommandResult Conflict(string error)
        => new(ResultStatus.Conflict, error);
}
public sealed class CommandResult<T> : CommandResult
{
    public T? Value { get; }

    private CommandResult(ResultStatus status, string? error, T? value)
        : base(status, error)
    {
        Value = value;
    }

    public static CommandResult<T> Ok(T value)
        => new(ResultStatus.Success, null, value);

    public static new CommandResult<T> Fail(string error)
        => new(ResultStatus.Failure, error, default);

    public static new CommandResult<T> NotFound(string error)
        => new(ResultStatus.NotFound, error, default);

    public static CommandResult<T> Conflict(string error, T value)
        => new(ResultStatus.Conflict, error, value);
}

public enum ResultStatus
{
    Success,
    Failure,
    NotFound,
    /// <summary>The request was valid but the data moved on (a stale save).</summary>
    Conflict
}