using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Events;
using RngHelpdesk.Operations.Events;

namespace RngHelpdesk.Operations.Tests.Events;

public class WomSyncTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryClanEventStore _events = new();
    private readonly InMemoryWomCompetitionStore _links = new();
    private readonly FakeWom _wom = new();

    private sealed class FakeWom : IWomClient
    {
        public bool Down { get; set; }
        public bool LinksToGroup { get; set; }
        public List<string> Calls { get; } = [];
        public Dictionary<long, List<WomParticipation>> Participations { get; } = [];
        public List<WomValuePoint> Timeline { get; set; } = [];
        private long _next = 100;

        private void Check()
        {
            if (Down) throw new WomException("down");
        }

        public Task<WomCompetition> CreateAsync(WomCompetitionSpec spec, CancellationToken ct = default)
        {
            Check();
            Calls.Add($"create:{spec.Metric}:{string.Join(",", spec.Participants)}");
            return Task.FromResult(new WomCompetition(_next++, "code"));
        }

        public Task EditAsync(long id, string code, WomCompetitionSpec spec, CancellationToken ct = default)
        {
            Check();
            Calls.Add($"edit:{id}:{string.Join(",", spec.Participants)}");
            return Task.CompletedTask;
        }

        public Task DeleteAsync(long id, string code, CancellationToken ct = default)
        {
            Check();
            Calls.Add($"delete:{id}");
            return Task.CompletedTask;
        }

        public Task UpdateAllAsync(long id, string code, CancellationToken ct = default)
        {
            Check();
            Calls.Add($"updateall:{id}");
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<WomParticipation>> GetParticipationsAsync(long id, CancellationToken ct = default)
        {
            Check();
            return Task.FromResult<IReadOnlyList<WomParticipation>>(Participations.GetValueOrDefault(id) ?? []);
        }

        public Task<long> GetOverallGainedAsync(string u, DateTimeOffset f, DateTimeOffset t, CancellationToken ct = default) => Task.FromResult(0L);

        public Task<IReadOnlyList<WomValuePoint>> GetTimelineAsync(string u, string m, DateTimeOffset f, DateTimeOffset t, CancellationToken ct = default)
        {
            Check();
            return Task.FromResult<IReadOnlyList<WomValuePoint>>(Timeline);
        }
    }

    private WomSync Sync() => new(_events, _links, _wom, _fixture.UserSummaryProjection);

    private EventLifecycle Lifecycle(IEventProgressSource source) =>
        new(_events, source, _fixture.UserSummaryProjection, _fixture.UserRepository, _fixture.EventDispatcher, Sync());

    private WomEventProgressSource Source() => new(_wom, _links, _fixture.UserSummaryProjection);

    private async Task AddMemberAsync(ulong id, string rsn)
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(id, $"user{id}"),
            [new RunescapeAccount(rsn)]);
    }

    private async Task<ClanEvent> AddEventAsync(string[] metrics, long? target = null, EventCategory category = EventCategory.Skilling)
    {
        var ev = ClanEvent.Create(1, "Cooking week", null, category, Now.AddHours(1), Now.AddDays(1), metrics, target, true, 100, null, Now);
        return await _events.AddAsync(ev);
    }

    [Fact]
    public async Task Sync_UpcomingEvent_CreatesOneCompetitionPerMetricWithAllMembers()
    {
        await AddMemberAsync(10, "Alpha");
        await AddMemberAsync(11, "Beta");
        var ev = await AddEventAsync(["Cooking", "Fishing"]);

        await Sync().SyncAllAsync(Now);

        Assert.Equal(["create:cooking:Alpha,Beta", "create:fishing:Alpha,Beta"], _wom.Calls);
    }

    [Fact]
    public async Task Sync_GroupLinked_SendsNoParticipantsAndDoesNotEditWhenMembersChange()
    {
        _wom.LinksToGroup = true;
        await AddMemberAsync(10, "Alpha");
        await AddEventAsync(["Cooking"]);

        await Sync().SyncAllAsync(Now);
        await AddMemberAsync(11, "Beta");
        await Sync().SyncAllAsync(Now.AddMinutes(1));

        Assert.Equal(["create:cooking:"], _wom.Calls);
    }

    [Fact]
    public async Task Sync_Repeated_DoesNothingUntilSomethingChanges()
    {
        await AddMemberAsync(10, "Alpha");
        await AddEventAsync(["Cooking"]);

        await Sync().SyncAllAsync(Now);
        await Sync().SyncAllAsync(Now.AddMinutes(1));
        Assert.Single(_wom.Calls);

        await AddMemberAsync(11, "Beta");
        await Sync().SyncAllAsync(Now.AddMinutes(2));

        Assert.Equal("edit:100:Alpha,Beta", _wom.Calls[1]);
    }

    [Fact]
    public async Task Sync_WomDown_StoresWarningAndRetriesAfterBackoff()
    {
        await AddMemberAsync(10, "Alpha");
        var ev = await AddEventAsync(["Cooking"]);
        _wom.Down = true;

        await Sync().SyncAllAsync(Now);
        Assert.Equal("down", (await _links.ListAsync(ev.Id)).Single().LastError);

        _wom.Down = false;
        await Sync().SyncAllAsync(Now.AddMinutes(1));
        Assert.Empty(_wom.Calls); // still backing off

        await Sync().SyncAllAsync(Now.AddMinutes(6));
        Assert.Single(_wom.Calls);
        Assert.Null((await _links.ListAsync(ev.Id)).Single().LastError);
    }

    [Fact]
    public async Task Sync_CancelledEvent_DeletesCompetitions()
    {
        await AddMemberAsync(10, "Alpha");
        var ev = await AddEventAsync(["Cooking"]);
        await Sync().SyncAllAsync(Now);

        ev.Cancel();
        await _events.SaveAsync(ev);
        await Sync().SyncAllAsync(Now.AddMinutes(1));
        await Sync().SyncAllAsync(Now.AddMinutes(2));

        Assert.Equal(["create:cooking:Alpha", "delete:100"], _wom.Calls);
        Assert.NotNull((await _links.ListAsync(ev.Id)).Single().DeletedUtc);
    }

    [Fact]
    public async Task Sync_LiveEventNearItsEnd_RefreshesParticipants()
    {
        await AddMemberAsync(10, "Alpha");
        var ev = await AddEventAsync(["Cooking"]);
        await Sync().SyncAllAsync(Now);
        ev.Start(Now.AddHours(2));
        await _events.SaveAsync(ev);
        await _events.EnrollAsync(ev.Id, [10], Now, default);

        await Sync().SyncAllAsync(ev.EndUtc.AddMinutes(-5)); // participants now enrolled: one edit
        await Sync().SyncAllAsync(ev.EndUtc.AddMinutes(-4));

        Assert.Contains("updateall:100", _wom.Calls);
    }

    [Fact]
    public async Task FinalData_SumsGainsOfAllAccountsAndMetrics()
    {
        await AddMemberAsync(10, "Alpha");
        var ev = await AddEventAsync(["Cooking", "Fishing"]);
        await Sync().SyncAllAsync(Now);
        _wom.Participations[100] = [new WomParticipation("alpha", 300)];
        _wom.Participations[101] = [new WomParticipation("Alpha", 200)];

        var data = await Source().GetFinalDataAsync(ev, [10, 11]);

        var progress = Assert.Single(data!.Progress);
        Assert.Equal(new ParticipantProgress(10, 500, null), progress);
    }

    [Fact]
    public async Task FinalData_WomDownOrNeverPushed_IsNull()
    {
        await AddMemberAsync(10, "Alpha");
        var ev = await AddEventAsync(["Cooking"]);

        Assert.Null(await Source().GetFinalDataAsync(ev, [10])); // never pushed

        await Sync().SyncAllAsync(Now);
        _wom.Down = true;
        Assert.Null(await Source().GetFinalDataAsync(ev, [10]));
    }

    [Fact]
    public async Task FinalData_RaceWithTarget_FindsWhenTargetWasReached()
    {
        await AddMemberAsync(10, "Alpha");
        var ev = await AddEventAsync(["Cooking"], target: 1000, category: EventCategory.XpRace);
        await Sync().SyncAllAsync(Now);
        _wom.Participations[100] = [new WomParticipation("Alpha", 1500)];
        _wom.Timeline =
        [
            new(Now.AddHours(3), 5000), new(Now.AddHours(5), 5600), new(Now.AddHours(7), 6500)
        ];

        var data = await Source().GetFinalDataAsync(ev, [10]);

        Assert.Equal(Now.AddHours(7), data!.Progress.Single().ReachedTargetUtc);
    }

    [Fact]
    public async Task Lifecycle_FinalizingEvent_CompletesOnceWomHasData()
    {
        await AddMemberAsync(10, "Alpha");
        var ev = await AddEventAsync(["Cooking"]);
        var lifecycle = Lifecycle(Source());
        await lifecycle.AdvanceAsync(Now.AddHours(2)); // starts, enrolls, pushes
        _wom.Down = true;
        await lifecycle.AdvanceAsync(ev.EndUtc.AddMinutes(1));
        Assert.Equal(EventStatus.Finalizing, (await _events.GetAsync(ev.Id))!.Status);

        _wom.Down = false;
        _wom.Participations[100] = [new WomParticipation("Alpha", 500)];
        await lifecycle.AdvanceAsync(ev.EndUtc.AddMinutes(2));

        Assert.Equal(EventStatus.Completed, (await _events.GetAsync(ev.Id))!.Status);
    }
}
