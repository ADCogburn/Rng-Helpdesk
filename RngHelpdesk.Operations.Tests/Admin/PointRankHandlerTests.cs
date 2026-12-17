using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Operations.Admin;

namespace RngHelpdesk.Operations.Tests.Admin;

public class PointRankHandlerTests
{
    private readonly OperationsTestFixture _fixture = new();

    private AddPointRankHandler AddHandler()
        => new(_fixture.RankThresholdProvider, _fixture.RankThresholdProvider, _fixture.RankReloader, _fixture.UserSummaryProjection);

    private RenamePointRankHandler RenameHandler()
        => new(_fixture.RankThresholdProvider, _fixture.RankThresholdProvider, _fixture.RankReloader, _fixture.UserSummaryProjection);

    private SetPointRankIconHandler IconHandler()
        => new(_fixture.RankThresholdProvider, _fixture.RankThresholdProvider, _fixture.RankReloader, _fixture.UserSummaryProjection);

    private DeletePointRankHandler DeleteHandler()
        => new(_fixture.RankThresholdProvider, _fixture.RankThresholdProvider, _fixture.RankReloader, _fixture.UserSummaryProjection);

    private async Task<ulong> CreateStaffAsync(ulong id, AppRole role)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"));
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
        return user.Id;
    }

    private async Task<ulong> CreateMemberWithPointsAsync(ulong id, int points)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"));
        user.AddClanPoints(TestUsers.DefaultActingUserId, points, "test");
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRepository.SaveAsync(user));
        return user.Id;
    }

    private async Task<RankRef> RankOfAsync(ulong id)
        => (await _fixture.UserSummaryProjection.GetByIdAsync(id))!.Rank;

    // -- Authorization --

    [Theory]
    [InlineData(AppRole.Administrator)]
    [InlineData(AppRole.Onyx)]
    [InlineData(AppRole.Zenyte)]
    [InlineData(AppRole.DeputyOwner)]
    [InlineData(AppRole.Member)]
    public async Task Handlers_ActorBelowOwner_AreRefused(AppRole role)
    {
        var actor = await CreateStaffAsync(1, role);

        var add = await AddHandler().Handle(new AddPointRankCommand("Onyxite", 5000, actor));
        var rename = await RenameHandler().Handle(new RenamePointRankCommand(3, "Steely", actor));
        var delete = await DeleteHandler().Handle(new DeletePointRankCommand(3, actor));

        Assert.Equal(ResultStatus.Failure, add.Status);
        Assert.Equal(ResultStatus.Failure, rename.Status);
        Assert.Equal(ResultStatus.Failure, delete.Status);
        Assert.Equal(17, (await _fixture.RankThresholdProvider.GetThresholdsAsync()).Count);
    }

    [Fact]
    public async Task Handlers_UnknownActor_AreRefused()
    {
        var result = await AddHandler().Handle(new AddPointRankCommand("Onyxite", 5000, 999));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }

    // -- Icons --

    [Fact]
    public async Task SetIcon_BelowOwner_IsRefused()
    {
        var actor = await CreateStaffAsync(1, AppRole.DeputyOwner);

        var result = await IconHandler().Handle(new SetPointRankIconCommand(3, "Sword", actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }

    [Fact]
    public async Task SetIcon_Owner_SetsLiveOnMembersThenClears()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var member = await CreateMemberWithPointsAsync(2, 120);

        var set = await IconHandler().Handle(new SetPointRankIconCommand(4, "Sword", actor));

        Assert.Equal(ResultStatus.Success, set.Status);
        Assert.Equal("Sword", (await RankOfAsync(member)).Icon);

        var clear = await IconHandler().Handle(new SetPointRankIconCommand(4, " ", actor));

        Assert.Equal(ResultStatus.Success, clear.Status);
        Assert.Null((await RankOfAsync(member)).Icon);
    }

    [Fact]
    public async Task SetIcon_RenameKeepsIcon()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        await IconHandler().Handle(new SetPointRankIconCommand(4, "Crown", actor));

        await RenameHandler().Handle(new RenamePointRankCommand(4, "Mith", actor));

        var rank = (await _fixture.RankThresholdProvider.GetThresholdsAsync()).Single(t => t.Rank.Id == 4).Rank;
        Assert.Equal("Crown", rank.Icon);
    }

    [Fact]
    public async Task SetIcon_UnknownNameOrRank_IsRejected()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        Assert.Equal(ResultStatus.Failure, (await IconHandler().Handle(new SetPointRankIconCommand(4, "Banana", actor))).Status);
        Assert.Equal(ResultStatus.NotFound, (await IconHandler().Handle(new SetPointRankIconCommand(999, "Sword", actor))).Status);
        Assert.Equal(ResultStatus.NotFound, (await IconHandler().Handle(new SetPointRankIconCommand(13, "Sword", actor))).Status);
    }

    // -- Add --

    [Theory]
    [InlineData(AppRole.Owner)]
    [InlineData(AppRole.SiteAdministrator)]
    public async Task Add_OwnerLevelActor_AddsRankAtAnyPointsAndLiveRecomputesMembers(AppRole role)
    {
        var actor = await CreateStaffAsync(1, role);
        var member = await CreateMemberWithPointsAsync(2, 120);
        Assert.Equal("Mithril", (await RankOfAsync(member)).Name);

        // Lands between Mithril (100) and Adamant (175), and below the member's points.
        var result = await AddHandler().Handle(new AddPointRankCommand("  Cobalt ", 110, actor));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal("Cobalt", result.Value!.Name);
        Assert.NotNull(result.Value.Id);
        Assert.Equal(result.Value, await RankOfAsync(member));
    }

    [Fact]
    public async Task Add_RankAboveDragonstone_BecomesTheTop()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var member = await CreateMemberWithPointsAsync(2, 3500);

        var result = await AddHandler().Handle(new AddPointRankCommand("Onyxite", 3400, actor));

        Assert.Equal(result.Value, await RankOfAsync(member));
    }

    [Theory]
    [InlineData("", 5000, "cannot be empty")]
    [InlineData("   ", 5000, "cannot be empty")]
    [InlineData("steel", 5000, "already exists")]
    [InlineData("Onyx", 5000, "staff rank name")]
    [InlineData("Deputy Owner", 5000, "staff rank name")]
    [InlineData("Fine", -1, "negative")]
    [InlineData("Fine", 50, "Steel already requires 50 points")]
    public async Task Add_InvalidInput_FailsAndChangesNothing(string name, int points, string expectedError)
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await AddHandler().Handle(new AddPointRankCommand(name, points, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains(expectedError, result.Error);
        Assert.Equal(17, (await _fixture.RankThresholdProvider.GetThresholdsAsync()).Count);
    }

    [Fact]
    public async Task Add_NameLongerThanTheLimit_Fails()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await AddHandler().Handle(new AddPointRankCommand(new string('x', 51), 5000, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }

    // -- Rename --

    [Fact]
    public async Task Rename_RefreshesTheRankNameCachedForMembersAndHistory()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var member = await CreateMemberWithPointsAsync(2, 60);

        var result = await RenameHandler().Handle(new RenamePointRankCommand(3, "Steely", actor));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(RankRef.Point(3, "Steely"), await RankOfAsync(member));

        var history = await _fixture.PointHistoryProjection.GetPointHistoryForUserAsync(member);
        Assert.Equal(RankRef.Point(3, "Steely"), history.Last().RankAfter);
        Assert.Equal(RankRef.Point(1, "Bronze"), history.Last().RankBefore);
    }

    [Fact]
    public async Task Rename_ToItsOwnNameInDifferentCase_Succeeds()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await RenameHandler().Handle(new RenamePointRankCommand(3, "STEEL", actor));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Theory]
    [InlineData("iron", "already exists")]
    [InlineData("Zenyte", "staff rank name")]
    [InlineData(" ", "cannot be empty")]
    public async Task Rename_InvalidName_Fails(string name, string expectedError)
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await RenameHandler().Handle(new RenamePointRankCommand(3, name, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains(expectedError, result.Error);
    }

    [Fact]
    public async Task Rename_UnknownOrStaffRank_ReturnsNotFound()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        Assert.Equal(ResultStatus.NotFound, (await RenameHandler().Handle(new RenamePointRankCommand(999, "Nope", actor))).Status);
        // Staff rows have no point-rank id to address them by.
        Assert.Equal(ResultStatus.NotFound, (await RenameHandler().Handle(new RenamePointRankCommand(0, "Nope", actor))).Status);
    }

    // -- Delete --

    [Fact]
    public async Task Delete_MembersDropToTheNextLowerRank_AndHistoryIsRecomputed()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var member = await CreateMemberWithPointsAsync(2, 60);
        Assert.Equal("Steel", (await RankOfAsync(member)).Name);

        var result = await DeleteHandler().Handle(new DeletePointRankCommand(3, actor));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(RankRef.Point(2, "Iron"), await RankOfAsync(member));

        var history = await _fixture.PointHistoryProjection.GetPointHistoryForUserAsync(member);
        Assert.Equal(RankRef.Point(2, "Iron"), history.Last().RankAfter);
        Assert.DoesNotContain(await _fixture.RankThresholdProvider.GetThresholdsAsync(), t => t.Rank.Id == 3);
    }

    [Fact]
    public async Task Delete_TheTopRank_DropsItsMembersToTheNextOne()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var member = await CreateMemberWithPointsAsync(2, 4000);

        await DeleteHandler().Handle(new DeletePointRankCommand(12, actor));

        Assert.Equal(RankRef.Point(11, "Diamond"), await RankOfAsync(member));
    }

    [Fact]
    public async Task Delete_TheLowestRank_Fails()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await DeleteHandler().Handle(new DeletePointRankCommand(1, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Contains("lowest rank", result.Error);
    }

    [Fact]
    public async Task Delete_UnknownRank_ReturnsNotFound()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await DeleteHandler().Handle(new DeletePointRankCommand(999, actor));

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Delete_DoesNotAffectStaffRanks()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var admin = await CreateStaffAsync(2, AppRole.Administrator);

        await DeleteHandler().Handle(new DeletePointRankCommand(12, actor));

        Assert.Equal(RankRef.Staff(StaffRank.Administrator), await RankOfAsync(admin));
    }
}
