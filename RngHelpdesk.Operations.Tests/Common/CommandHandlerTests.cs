using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Domain.Common;

namespace RngHelpdesk.Operations.Tests.Common;

public class CommandHandlerTests
{
    [Fact]
    public async Task ExecuteAsync_DomainException_ReturnsFailureWithMessage()
    {
        var result = await CommandHandler.ExecuteAsync(() => throw new DomainException("Rule broken."));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("Rule broken.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_ArgumentException_ReturnsFailureWithMessage()
    {
        var result = await CommandHandler.ExecuteAsync(() => throw new ArgumentException("Bad input."));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }

    [Fact]
    public async Task ExecuteAsync_AggregateNotFound_ReturnsNotFound()
    {
        var result = await CommandHandler.ExecuteAsync(() => throw new AggregateNotFoundException("User", 1));

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task ExecuteAsync_UnexpectedException_Propagates()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CommandHandler.ExecuteAsync(() => throw new InvalidOperationException("Database is down.")));
    }

    [Fact]
    public async Task ExecuteAsyncOfT_UnexpectedException_Propagates()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CommandHandler.ExecuteAsync<int>(() => throw new InvalidOperationException("Database is down.")));
    }
}
