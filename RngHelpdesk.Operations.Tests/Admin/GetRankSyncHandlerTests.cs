using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Ranks;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Operations.Admin;

namespace RngHelpdesk.Operations.Tests.Admin;

public class GetRankSyncHandlerTests
{
    private readonly OperationsTestFixture _fixture = new();
    private readonly FakeWom _wom = new();

    private sealed class FakeWom : IWomClient
    {
        public bool Linked { get; set; } = true;
        public bool Down { get; set; }
        public List<WomGroupMember> Members { get; } = [];
        public bool LinksToGroup => Linked;

        public Task<IReadOnlyList<WomGroupMember>> GetGroupMembersAsync(CancellationToken ct = default) =>
            Down ? throw new WomException("down") : Task.FromResult<IReadOnlyList<WomGroupMember>>(Members);

        public Task<WomCompetition> CreateAsync(WomCompetitionSpec spec, CancellationToken ct = default) => throw new NotSupportedException();
        public Task EditAsync(long id, string verificationCode, WomCompetitionSpec spec, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(long id, string verificationCode, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateAllAsync(long id, string verificationCode, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WomParticipation>> GetParticipationsAsync(long id, IReadOnlyList<string> metrics, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<long> GetOverallGainedAsync(string username, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WomValuePoint>> GetTimelineAsync(string username, string metric, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private GetRankSyncHandler Handler() => new(_fixture.UserSummaryProjection, _wom, _fixture.RankThresholdProvider);

    private async Task AddAsync(ulong id, string[] rsns, AppRole role = AppRole.Member)
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(id, $"user{id}"),
            rsns.Select(r => new RunescapeAccount(r)));

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
    }

    private Task<RankSyncView> RunAsync(ulong actor = 1)
    {
        var r = Handler().Handle(new GetRankSyncQuery { ActingUserId = actor }).GetAwaiter().GetResult();
        return Task.FromResult(r.Value!);
    }

    [Fact]
    public async Task ListsOnlyMismatches_WithDirection()
    {
        await AddAsync(1, ["boss"], AppRole.Owner);
        await AddAsync(10, ["synced"]);          // Bronze, role bronze
        await AddAsync(11, ["behind"], AppRole.Owner);   // site Owner, clan still Deputy Owner
        await AddAsync(12, ["ahead"]);
        await AddAsync(13, ["ghost"]);
        _wom.Members.AddRange([
            new("Boss", "owner"), new("synced", "bronze"), new("behind", "deputy_owner"), new("ahead", "dragonstone")]);

        var view = await RunAsync();

        Assert.True(view.Configured);
        Assert.DoesNotContain(view.Items, i => i.Rsn == "synced" || i.Rsn == "boss");
        Assert.Equal(RankSyncStatus.NeedsRankUp, view.Items.Single(i => i.Rsn == "behind").Status);
        Assert.Equal(RankSyncStatus.ClanRankHigher, view.Items.Single(i => i.Rsn == "ahead").Status);
        Assert.Equal(RankSyncStatus.NotInGroup, view.Items.Single(i => i.Rsn == "ghost").Status);
    }

    [Fact]
    public async Task NotConfigured_ReturnsEmpty()
    {
        await AddAsync(1, ["boss"], AppRole.Owner);
        _wom.Linked = false;
        var view = await RunAsync();
        Assert.False(view.Configured);
        Assert.Empty(view.Items);
    }

    [Fact]
    public async Task WomDown_ReturnsError()
    {
        await AddAsync(1, ["boss"], AppRole.Owner);
        _wom.Down = true;
        Assert.Equal("down", (await RunAsync()).Error);
    }

    [Fact]
    public async Task Member_IsRefused()
    {
        await AddAsync(10, ["plain"]);
        var r = await Handler().Handle(new GetRankSyncQuery { ActingUserId = 10 });
        Assert.False(r.Success);
    }
}
