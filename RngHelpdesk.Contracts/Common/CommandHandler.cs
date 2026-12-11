using RngHelpdesk.Domain.Common;

namespace RngHelpdesk.Contracts.Common;

/// <summary>
/// Command Handler wraps the try/catch pattern around handler logic that calls Domain or Infra work.
/// Expected rejections (a broken domain rule, a missing aggregate, an invalid argument) become a
/// <see cref="CommandResult"/>. Anything else (a database outage, a bug) is not caught: it
/// propagates to the API's exception handler, which logs it and answers 500, instead of being
/// passed off to the caller as a bad request.
/// </summary>
public static class CommandHandler
{
    public static async Task<CommandResult> ExecuteAsync(Func<Task> action)
    {
        try
        {
            await action();
            return CommandResult.Ok();
        }
        catch (AggregateNotFoundException ex)
        {
            return CommandResult.NotFound(ex.Message);
        }
        catch (Exception ex) when (IsExpectedRejection(ex))
        {
            return CommandResult.Fail(ex.Message);
        }
    }

    public static async Task<CommandResult<T>> ExecuteAsync<T>(Func<Task<T>> action)
    {
        try
        {
            var value = await action();
            return CommandResult<T>.Ok(value);
        }
        catch (AggregateNotFoundException ex)
        {
            return CommandResult<T>.NotFound(ex.Message);
        }
        catch (Exception ex) when (IsExpectedRejection(ex))
        {
            return CommandResult<T>.Fail(ex.Message);
        }
    }

    // ArgumentException covers domain value-object guards (e.g. RunescapeAccount's empty-name check).
    private static bool IsExpectedRejection(Exception ex) =>
        ex is DomainException or ArgumentException;
}
