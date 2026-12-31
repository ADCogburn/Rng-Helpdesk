using Microsoft.Extensions.Logging.Abstractions;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Points.Commands;
using RngHelpdesk.Operations.Common;
using RngHelpdesk.Contracts.Points;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Points;
using RngHelpdesk.Operations.Points;

namespace RngHelpdesk.Operations.Tests.Points;

public class ActivityPointsTests
{
    // 2026-12-02: the month being paid is November 2026.
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 1, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly November = new(2026, 11, 1);

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryActivityPointsStore _store = new();
    private readonly FakeWom _wom = new();
    private readonly RecordingNotifier _notifier = new();

    private sealed class FakeWom : IWomClient
    {
        public bool Down { get; set; }
        public Dictionary<string, long> Gains { get; } = [];
        public List<(string Name, DateTimeOffset From, DateTimeOffset To)> Calls { get; } = [];
        public bool LinksToGroup => false;

        public Task<IReadOnlyList<WomGroupMember>> GetGroupMembersAsync(CancellationToken ct = default) => throw new NotSupportedException();

        public Task<long> GetOverallGainedAsync(string username, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default)
        {
            if (Down) throw new WomException("down");
            Calls.Add((username, from, to));
            return Task.FromResult(Gains.GetValueOrDefault(username));
        }

        public Task<WomCompetition> CreateAsync(WomCompetitionSpec spec, CancellationToken ct = default) => throw new NotSupportedException();
        public Task EditAsync(long id, string verificationCode, WomCompetitionSpec spec, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(long id, string verificationCode, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateAllAsync(long id, string verificationCode, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WomParticipation>> GetParticipationsAsync(long id, IReadOnlyList<string> metrics, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WomValuePoint>> GetTimelineAsync(string username, string metric, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class SpyAddPoints : ICommandHandler<AddPointsToUserRequest>
    {
        public List<AddPointsToUserRequest> Requests { get; } = [];

        public Task<CommandResult> Handle(AddPointsToUserRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(CommandResult.Ok());
        }
    }

    private ActivityPointsRunner Runner() => new(
        _store, _fixture.UserSummaryProjection, _wom,
        new AddPointsToUserHandler(_fixture.UserRepository, _fixture.EventDispatcher, _notifier),
        NullLogger<ActivityPointsRunner>.Instance);

    private async Task AddMemberAsync(ulong id, string[] rsns, AppRole role = AppRole.Member)
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(id, $"user{id}"),
            rsns.Select(r => new RunescapeAccount(r)));

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
    }

    private async Task<int> PointsAsync(ulong id) => (await _fixture.UserSummaryProjection.GetByIdAsync(id))!.ClanPoints;

    [Fact]
    public async Task Run_PaysMembersAtOrAboveTheMinimum_NotBelow()
    {
        await AddMemberAsync(1, ["owner1"], AppRole.Owner);
        await AddMemberAsync(10, ["exact"]);
        await AddMemberAsync(11, ["short"]);
        _wom.Gains["exact"] = 150_000;
        _wom.Gains["short"] = 149_999;

        Assert.True(await Runner().RunAsync(Now));

        Assert.Equal(5, await PointsAsync(10));
        Assert.Equal(0, await PointsAsync(11));
        Assert.Equal((10UL, 5, "monthly activity, November 2026"), Assert.Single(_notifier.Sent));
        Assert.All(_wom.Calls, c => { Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), c.From); Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), c.To); });
    }

    [Fact]
    public async Task Run_UsesTheBestSingleRsn_NotTheSum()
    {
        await AddMemberAsync(1, ["owner1"], AppRole.Owner);
        await AddMemberAsync(10, ["main", "alt"]);
        await AddMemberAsync(11, ["big", "small"]);
        _wom.Gains["main"] = 100_000;
        _wom.Gains["alt"] = 100_000;
        _wom.Gains["big"] = 150_000;
        _wom.Gains["small"] = 10_000;

        await Runner().RunAsync(Now);

        Assert.Equal(0, await PointsAsync(10)); // 200k across two RSNs doesn't count
        Assert.Equal(5, await PointsAsync(11));
    }

    [Fact]
    public async Task Run_SkipsDeactivatedMembers()
    {
        await AddMemberAsync(1, ["owner1"], AppRole.Owner);
        await AddMemberAsync(10, ["gone"]);
        _wom.Gains["gone"] = 1_000_000;
        var user = await _fixture.UserRepository.GetByIdAsync(10);
        user.Deactivate(TestUsers.DefaultActingUserId);
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRepository.SaveAsync(user));

        await Runner().RunAsync(Now);

        Assert.Equal(0, await PointsAsync(10));
        Assert.DoesNotContain(_wom.Calls, c => c.Name == "gone");
    }

    [Fact]
    public async Task Run_RepeatingOrRestarting_NeverPaysTwice()
    {
        await AddMemberAsync(1, ["owner1"], AppRole.Owner);
        await AddMemberAsync(10, ["busy"]);
        _wom.Gains["busy"] = 200_000;

        Assert.True(await Runner().RunAsync(Now));
        Assert.False(await Runner().RunAsync(Now.AddHours(1)));

        Assert.Equal(5, await PointsAsync(10));
        Assert.Single(_notifier.Sent);
    }

    [Fact]
    public async Task Run_ARestartMidRun_SkipsMembersAlreadyPaid()
    {
        await AddMemberAsync(1, ["owner1"], AppRole.Owner);
        await AddMemberAsync(10, ["busy"]);
        _wom.Gains["busy"] = 200_000;
        // The earlier run paid the member and died before marking the month done.
        await _store.TryClaimAsync(November, 10, 5, Now);

        Assert.True(await Runner().RunAsync(Now));

        Assert.Equal(0, await PointsAsync(10));
        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Run_WhenWiseOldManIsDown_AwardsNothingAndRetriesLater()
    {
        await AddMemberAsync(1, ["owner1"], AppRole.Owner);
        await AddMemberAsync(10, ["busy"]);
        _wom.Gains["busy"] = 200_000;
        _wom.Down = true;

        Assert.False(await Runner().RunAsync(Now));
        Assert.False(await _store.IsMonthDoneAsync(November));
        Assert.Equal(0, await PointsAsync(10));

        _wom.Down = false;
        Assert.True(await Runner().RunAsync(Now.AddHours(1)));
        Assert.Equal(5, await PointsAsync(10));
    }

    [Fact]
    public async Task Run_UsesSavedSettings_AndTheirEditorAsActingUser()
    {
        await AddMemberAsync(1, ["owner1"], AppRole.Owner);
        await AddMemberAsync(2, ["siteadmin"], AppRole.SiteAdministrator);
        await AddMemberAsync(10, ["busy"]);
        _wom.Gains["busy"] = 60_000;
        await _store.SaveSettingsAsync(50_000, 9, 2);

        var spy = new SpyAddPoints();
        await new ActivityPointsRunner(_store, _fixture.UserSummaryProjection, _wom, spy, NullLogger<ActivityPointsRunner>.Instance).RunAsync(Now);

        var request = Assert.Single(spy.Requests);
        Assert.Equal((2UL, 10UL, 9), (request.ActingUserId, request.UserId, request.Points));
    }

    [Fact]
    public void PreviousMonth_IsTheMonthBeforeNow()
    {
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), ActivityPointsRunner.PreviousMonth(Now).Start);
        Assert.Equal(new DateTimeOffset(2025, 12, 1, 0, 0, 0, TimeSpan.Zero),
            ActivityPointsRunner.PreviousMonth(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)).Start);
    }

    [Theory]
    [InlineData(AppRole.Owner, true)]
    [InlineData(AppRole.SiteAdministrator, true)]
    [InlineData(AppRole.Administrator, false)]
    [InlineData(AppRole.Member, false)]
    public async Task Settings_OnlyOwnerLevelStaffCanReadOrSave(AppRole role, bool allowed)
    {
        await AddMemberAsync(5, ["someone"], role);
        var save = await new SaveActivityPointsSettingsHandler(_store, _fixture.UserSummaryProjection)
            .Handle(new SaveActivityPointsSettingsCommand(1_000, 3, 5));
        var read = await new GetActivityPointsSettingsHandler(_store, _fixture.UserSummaryProjection)
            .Handle(new GetActivityPointsSettingsQuery { ActingUserId = 5 });

        Assert.Equal(allowed, save.Success);
        Assert.Equal(allowed, read.Success);
        Assert.Equal(allowed ? 1_000 : ActivityPointsSettings.DefaultMinimumXp, (await _store.GetSettingsAsync()).MinimumXp);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(100, 0)]
    public async Task Settings_RejectLessThanOne(int xp, int points)
    {
        await AddMemberAsync(5, ["owner5"], AppRole.Owner);

        var result = await new SaveActivityPointsSettingsHandler(_store, _fixture.UserSummaryProjection)
            .Handle(new SaveActivityPointsSettingsCommand(xp, points, 5));

        Assert.False(result.Success);
    }
}
