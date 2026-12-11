using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Infrastructure.Persistence.EventStore;

namespace RngHelpdesk.Api.Errors;

/// <summary>
/// Answers 409 when two writes to the same member's event stream race and this one lost.
/// It is an expected outcome, not a fault: the caller can reload and retry. Every other
/// unhandled exception falls through to the default handler, which logs it and answers 500.
/// </summary>
public sealed class ConcurrencyConflictExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ConcurrencyConflictExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ConcurrencyConflictException)
            return false;

        logger.LogWarning(exception, "Concurrent write rejected for {Path}.", httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "This member was changed by someone else at the same time. Reload and try again."
            }
        });
    }
}
