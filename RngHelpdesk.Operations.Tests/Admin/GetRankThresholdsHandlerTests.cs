using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Queries;
using RngHelpdesk.Operations.Admin;

namespace RngHelpdesk.Operations.Tests.Admin;

public class GetRankThresholdsHandlerTests
{
    private readonly OperationsTestFixture _fixture = new();

    private GetRankThresholdsHandler CreateHandler()
        => new(_fixture.RankThresholdProvider);

    [Fact]
    public async Task Handle_ReturnsEveryConfiguredThreshold()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(new GetRankThresholdsQuery());

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(17, result.Value!.Thresholds.Count);
        Assert.Contains(result.Value.Thresholds, t => t.Rank == RankRef.Point(1, "Bronze") && t.PointsRequired == 0);
        Assert.Contains(result.Value.Thresholds, t => t.Rank == RankRef.Point(12, "Dragonstone") && t.PointsRequired == 3000);
    }

    [Fact]
    public async Task Handle_ReflectsAPreviousUpdate()
    {
        await _fixture.RankThresholdProvider.UpdatePointsRequiredAsync(RankRef.Point(2, "Iron"), 25);

        var handler = CreateHandler();

        var result = await handler.Handle(new GetRankThresholdsQuery());

        Assert.Equal(25, result.Value!.Thresholds.Single(t => t.Rank == RankRef.Point(2, "Iron")).PointsRequired);
    }
}
