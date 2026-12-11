using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RngHelpdesk.Api.Errors;
using RngHelpdesk.Infrastructure.Persistence.EventStore;

namespace RngHelpdesk.Api.Tests.Errors;

public class ConcurrencyConflictExceptionHandlerTests
{
    private static (ConcurrencyConflictExceptionHandler handler, HttpContext context) Create()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails();
        var provider = services.BuildServiceProvider();

        var handler = new ConcurrencyConflictExceptionHandler(
            provider.GetRequiredService<IProblemDetailsService>(),
            NullLogger<ConcurrencyConflictExceptionHandler>.Instance);

        var context = new DefaultHttpContext { RequestServices = provider };
        context.Response.Body = new MemoryStream();
        return (handler, context);
    }

    [Fact]
    public async Task TryHandleAsync_ConcurrencyConflict_Answers409()
    {
        var (handler, context) = Create();

        var handled = await handler.TryHandleAsync(
            context, new ConcurrencyConflictException("User", 1, 3), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
    }

    [Fact]
    public async Task TryHandleAsync_OtherException_LeavesItToTheDefaultHandler()
    {
        var (handler, context) = Create();

        var handled = await handler.TryHandleAsync(
            context, new InvalidOperationException("Database is down."), CancellationToken.None);

        Assert.False(handled);
    }
}
