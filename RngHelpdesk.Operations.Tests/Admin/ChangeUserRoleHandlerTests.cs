using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Contracts.Users.Commands;
using RngHelpdesk.Operations.Admin;

namespace RngHelpdesk.Operations.Tests.Admin;

public class ChangeUserRoleHandlerTests
{
    private readonly OperationsTestFixture _fixture = new();

    private ChangeUserRoleHandler CreateHandler()
        => new(_fixture.UserRoleService, _fixture.UserSummaryProjection, _fixture.EventDispatcher);

    private async Task<ulong> CreateMemberAsync(ulong id, AppRole role = AppRole.Member)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"));

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));

        return user.Id;
    }

    [Fact]
    public async Task Handle_TargetUserDoesNotExist_ReturnsFailure()
    {
        var owner = await CreateMemberAsync(1, AppRole.Owner);
        var handler = CreateHandler();

        var result = await handler.Handle(new ChangeUserRoleCommand(owner, TargetUserId: 999, AppRole.Administrator));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("User not found.", result.Error);
    }

    [Fact]
    public async Task Handle_NewRoleMatchesCurrentRole_ReturnsFailure()
    {
        var owner = await CreateMemberAsync(1, AppRole.Owner);
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        var handler = CreateHandler();

        var result = await handler.Handle(new ChangeUserRoleCommand(owner, user.Id, AppRole.Member));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("User role is already set to the requested role.", result.Error);
    }

    [Fact]
    public async Task Handle_ValidRequest_ChangesRoleAndIsVisibleOnReadStore()
    {
        var owner = await CreateMemberAsync(1, AppRole.Owner);
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        var handler = CreateHandler();

        var result = await handler.Handle(new ChangeUserRoleCommand(owner, user.Id, AppRole.Administrator));

        Assert.Equal(ResultStatus.Success, result.Status);
        var summary = await _fixture.UserSummaryProjection.GetByIdAsync(user.Id);
        Assert.NotNull(summary);
        Assert.Equal(AppRole.Administrator, summary!.AppRole);
    }

    [Fact]
    public async Task Handle_UserRoleServiceThrows_ReturnsFailureInsteadOfPropagating()
    {
        var owner = await CreateMemberAsync(1, AppRole.Owner);
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        var handler = new ChangeUserRoleHandler(
            new ThrowingUserRoleService(new InvalidOperationException("Concurrency conflict: Expected version 0, but current version is 1.")),
            _fixture.UserSummaryProjection,
            _fixture.EventDispatcher);

        var result = await handler.Handle(new ChangeUserRoleCommand(owner, user.Id, AppRole.Administrator));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("Concurrency conflict: Expected version 0, but current version is 1.", result.Error);
    }

    [Theory]
    [InlineData(AppRole.Administrator)]
    [InlineData(AppRole.Onyx)]
    [InlineData(AppRole.Zenyte)]
    [InlineData(AppRole.DeputyOwner)]
    public async Task Handle_OwnerAssignsAStaffTier_RankShowsTheTier(AppRole tier)
    {
        var owner = await CreateMemberAsync(1, AppRole.Owner);
        var member = await CreateMemberAsync(2);

        var result = await CreateHandler().Handle(new ChangeUserRoleCommand(owner, member, tier));

        Assert.Equal(ResultStatus.Success, result.Status);
        var summary = await _fixture.UserSummaryProjection.GetByIdAsync(member);
        Assert.Equal(tier, summary!.AppRole);
        Assert.Equal(tier.ToString(), summary.Rank.Name);
        Assert.True(summary.Rank.IsStaff);
    }

    [Fact]
    public async Task Handle_StaffRankRemoved_ReturnsToThePointRank()
    {
        var owner = await CreateMemberAsync(1, AppRole.Owner);
        var member = await CreateMemberAsync(2, AppRole.Zenyte);

        var result = await CreateHandler().Handle(new ChangeUserRoleCommand(owner, member, AppRole.Member));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(RankRef.Point(1, "Bronze"), (await _fixture.UserSummaryProjection.GetByIdAsync(member))!.Rank);
    }

    [Theory]
    [InlineData(AppRole.Administrator)]
    [InlineData(AppRole.DeputyOwner)]
    public async Task Handle_ActorIsNotOwnerLevel_Fails(AppRole actorRole)
    {
        var actor = await CreateMemberAsync(1, actorRole);
        var member = await CreateMemberAsync(2);

        var result = await CreateHandler().Handle(new ChangeUserRoleCommand(actor, member, AppRole.Administrator));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal(AppRole.Member, (await _fixture.UserSummaryProjection.GetByIdAsync(member))!.AppRole);
    }

    [Fact]
    public async Task Handle_OwnerRankCannotBeAssignedOrChanged()
    {
        var owner = await CreateMemberAsync(1, AppRole.Owner);
        var other = await CreateMemberAsync(2, AppRole.Owner);
        var member = await CreateMemberAsync(3);

        Assert.Equal(ResultStatus.Failure, (await CreateHandler().Handle(new ChangeUserRoleCommand(owner, member, AppRole.Owner))).Status);
        Assert.Equal(ResultStatus.Failure, (await CreateHandler().Handle(new ChangeUserRoleCommand(owner, other, AppRole.Member))).Status);
    }

    [Fact]
    public async Task Handle_SiteAdministratorAssignsAndRemovesSiteAdministrator()
    {
        var siteAdmin = await CreateMemberAsync(1, AppRole.SiteAdministrator);
        var member = await CreateMemberAsync(2);

        Assert.Equal(ResultStatus.Success, (await CreateHandler().Handle(new ChangeUserRoleCommand(siteAdmin, member, AppRole.SiteAdministrator))).Status);

        var summary = await _fixture.UserSummaryProjection.GetByIdAsync(member);
        Assert.Equal(AppRole.SiteAdministrator, summary!.AppRole);
        Assert.Equal(RankRef.Staff(StaffRank.Administrator), summary.Rank);

        Assert.Equal(ResultStatus.Success, (await CreateHandler().Handle(new ChangeUserRoleCommand(siteAdmin, member, AppRole.Member))).Status);
    }

    [Fact]
    public async Task Handle_OwnerCannotAssignSeeOrRemoveSiteAdministrator()
    {
        var owner = await CreateMemberAsync(1, AppRole.Owner);
        var member = await CreateMemberAsync(2);
        var siteAdmin = await CreateMemberAsync(3, AppRole.SiteAdministrator);

        Assert.Equal(ResultStatus.Failure, (await CreateHandler().Handle(new ChangeUserRoleCommand(owner, member, AppRole.SiteAdministrator))).Status);

        var result = await CreateHandler().Handle(new ChangeUserRoleCommand(owner, siteAdmin, AppRole.Member));
        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("User not found.", result.Error);
        Assert.Equal(AppRole.SiteAdministrator, (await _fixture.UserSummaryProjection.GetByIdAsync(siteAdmin))!.AppRole);
    }
}
