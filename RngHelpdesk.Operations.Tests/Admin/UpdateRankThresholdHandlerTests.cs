using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Operations.Admin;

namespace RngHelpdesk.Operations.Tests.Admin;

public class UpdateRankThresholdHandlerTests
{
    private readonly OperationsTestFixture _fixture = new();

    private UpdateRankThresholdHandler CreateHandler()
        => new(_fixture.RankThresholdProvider, _fixture.RankThresholdProvider, _fixture.UserSummaryProjection);

    [Fact]
    public async Task Handle_ValidUpdateBetweenNeighbors_SucceedsAndPersists()
    {
        var handler = CreateHandler();

        // Steel sits between Iron (10) and Mithril (100).
        var result = await handler.Handle(new UpdateRankThresholdCommand(Rank.Steel, 60));

        Assert.Equal(ResultStatus.Success, result.Status);

        var thresholds = await _fixture.RankThresholdProvider.GetThresholdsAsync();
        Assert.Equal(60, thresholds.Single(t => t.Rank == Rank.Steel).PointsRequired);
    }

    [Fact]
    public async Task Handle_RankNotConfigurable_ReturnsFailure()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(new UpdateRankThresholdCommand((Rank)999, 100));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains("has no configurable point threshold", result.Error);
    }

    [Fact]
    public async Task Handle_PointsRequiredNotGreaterThanPreviousRank_ReturnsFailure()
    {
        var handler = CreateHandler();

        // Steel's previous neighbor, Iron, requires 10 points.
        var result = await handler.Handle(new UpdateRankThresholdCommand(Rank.Steel, 10));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains("must be greater than Iron's threshold", result.Error);
    }

    [Fact]
    public async Task Handle_PointsRequiredNotLessThanNextRank_ReturnsFailure()
    {
        var handler = CreateHandler();

        // Steel's next neighbor, Mithril, requires 100 points.
        var result = await handler.Handle(new UpdateRankThresholdCommand(Rank.Steel, 100));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains("must be less than Mithril's threshold", result.Error);
    }

    [Fact]
    public async Task Handle_LowestRankUpdate_OnlyChecksNextNeighbor()
    {
        var handler = CreateHandler();

        // Bronze has no previous neighbor; any value below Iron's (10) is valid, including 0.
        var result = await handler.Handle(new UpdateRankThresholdCommand(Rank.Bronze, 0));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Fact]
    public async Task Handle_HighestConfigurableRankUpdate_OnlyChecksPreviousNeighbor()
    {
        var handler = CreateHandler();

        // Dragonstone has no next neighbor among configurable ranks.
        var result = await handler.Handle(new UpdateRankThresholdCommand(Rank.Dragonstone, 6000));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    private async Task<ulong> CreateStaffAsync(ulong id, AppRole role)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"));
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
        return user.Id;
    }

    [Theory]
    [InlineData(AppRole.Owner)]
    [InlineData(AppRole.SiteAdministrator)]
    public async Task Handle_OwnerLevelActorEditsAStaffRankThreshold_Succeeds(AppRole role)
    {
        var actor = await CreateStaffAsync(1, role);

        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(Rank.Onyx, 13500, actor));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Theory]
    [InlineData(AppRole.Administrator)]
    [InlineData(AppRole.DeputyOwner)]
    public async Task Handle_OtherStaffEditAStaffRankThreshold_Fails(AppRole role)
    {
        var actor = await CreateStaffAsync(1, role);

        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(Rank.Onyx, 13500, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
        var thresholds = await _fixture.RankThresholdProvider.GetThresholdsAsync();
        Assert.Equal(13000, thresholds.Single(t => t.Rank == Rank.Onyx).PointsRequired);
    }

    [Fact]
    public async Task Handle_AnyStaffEditAPointRankThreshold_Succeeds()
    {
        var actor = await CreateStaffAsync(1, AppRole.Administrator);

        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(Rank.Steel, 60, actor));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Fact]
    public async Task Handle_StaffRankThresholdsStayInOrderAboveDragonstone()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(Rank.Administrator, 3000, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }

    [Fact]
    public async Task Resolve_StaffRankThresholdsNeverEarnAStaffRank()
    {
        var resolver = new RankResolver(await _fixture.RankThresholdProvider.GetThresholdsAsync());

        Assert.Equal(Rank.Dragonstone, resolver.Resolve(AppRole.Member, 5_000_000));
    }
}
