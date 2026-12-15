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
        => new(_fixture.RankThresholdProvider, _fixture.RankThresholdProvider, _fixture.RankReloader, _fixture.UserSummaryProjection);

    [Fact]
    public async Task Handle_ValidUpdate_SucceedsAndPersists()
    {
        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(RankRef.Point(3, "Steel"), 60));

        Assert.Equal(ResultStatus.Success, result.Status);

        var thresholds = await _fixture.RankThresholdProvider.GetThresholdsAsync();
        Assert.Equal(60, thresholds.Single(t => t.Rank.Id == 3).PointsRequired);
    }

    [Fact]
    public async Task Handle_PointRankMovesPastItsNeighbours_Succeeds()
    {
        // Ranks order by points, so a rank may jump over its neighbours.
        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(RankRef.Point(3, "Steel"), 120));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Fact]
    public async Task Handle_RankNotConfigurable_ReturnsFailure()
    {
        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(new RankRef(999, "Nope"), 100));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains("has no configurable point threshold", result.Error);
    }

    [Fact]
    public async Task Handle_PointsRequiredAlreadyTakenByAnotherPointRank_ReturnsFailure()
    {
        // Iron requires 10 points.
        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(RankRef.Point(3, "Steel"), 10));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains("Iron already requires 10 points", result.Error);
    }

    [Fact]
    public async Task Handle_LowestRankMovedAboveZero_ReturnsFailure()
    {
        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(RankRef.Point(1, "Bronze"), 5));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains("must stay at 0", result.Error);
    }

    [Fact]
    public async Task Handle_RankAddressedByIdOnly_IgnoresTheNameOnTheCommand()
    {
        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(new RankRef(3, string.Empty), 60));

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

        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(RankRef.Staff(StaffRank.Onyx), 13500, actor));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Theory]
    [InlineData(AppRole.Administrator)]
    [InlineData(AppRole.DeputyOwner)]
    public async Task Handle_OtherStaffEditAStaffRankThreshold_Fails(AppRole role)
    {
        var actor = await CreateStaffAsync(1, role);

        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(RankRef.Staff(StaffRank.Onyx), 13500, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
        var thresholds = await _fixture.RankThresholdProvider.GetThresholdsAsync();
        Assert.Equal(13000, thresholds.Single(t => t.Rank.Name == "Onyx").PointsRequired);
    }

    [Fact]
    public async Task Handle_AnyStaffEditAPointRankThreshold_Succeeds()
    {
        var actor = await CreateStaffAsync(1, AppRole.Administrator);

        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(RankRef.Point(3, "Steel"), 60, actor));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Fact]
    public async Task Handle_StaffRankGuideIsIndependentOfPointRanks()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await CreateHandler().Handle(new UpdateRankThresholdCommand(RankRef.Staff(StaffRank.Administrator), 3000, actor));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Fact]
    public async Task Resolve_StaffRankThresholdsNeverEarnAStaffRank()
    {
        var resolver = new RankResolver(await _fixture.RankThresholdProvider.GetThresholdsAsync());

        Assert.Equal(RankRef.Point(12, "Dragonstone"), resolver.Resolve(AppRole.Member, 5_000_000));
    }
}
