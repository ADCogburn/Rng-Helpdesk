using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Persistence.Events;
using RngHelpdesk.Operations.Events;
using RngHelpdesk.Operations.Points;

namespace RngHelpdesk.Operations.Tests.Events;

public class EventLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryClanEventStore _store = new();
    private readonly FakeSource _source = new();
    private readonly FakeClock _clock = new(Now);

    private sealed class FakeClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Value { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Value;
    }

    private sealed class FakeSource : IEventProgressSource
    {
        public EventFinalData? Data { get; set; }
        public Task<EventFinalData?> GetFinalDataAsync(ClanEvent e, IReadOnlyCollection<ulong> ids, CancellationToken ct = default) =>
            Task.FromResult(Data);
    }

    private readonly RecordingNotifier _notifier = new();

    private EventLifecycle Lifecycle() =>
        new(_store, _source, _fixture.UserSummaryProjection, _fixture.UserRepository, _fixture.EventDispatcher, notifier: _notifier);

    private SaveEventHandler SaveHandler() => new(_store, _fixture.UserSummaryProjection, _clock);

    private async Task<ulong> AddMemberAsync(ulong id, AppRole role = AppRole.Member)
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(id, $"user{id}"));

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));

        return id;
    }

    private async Task<long> CreateEventAsync(ulong staff, bool autoEnroll = true, long? target = null,
        EventCategory category = EventCategory.Skilling)
    {
        var result = await SaveHandler().Handle(new SaveEventCommand(staff, null, "Cooking week", null, category,
            Now.AddHours(1), Now.AddDays(1), ["Cooking"], target, autoEnroll, 100, null));
        Assert.True(result.Success, result.Error);
        return result.Value;
    }

    [Fact]
    public async Task Save_MemberCannotCreate()
    {
        var member = await AddMemberAsync(10);

        var result = await SaveHandler().Handle(new SaveEventCommand(member, null, "x", null, EventCategory.Skilling,
            Now.AddHours(1), Now.AddDays(1), ["Cooking"], null));

        Assert.False(result.Success);
    }

    [Fact]
    public async Task Save_InvalidEvent_ReturnsFailure()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);

        var result = await SaveHandler().Handle(new SaveEventCommand(staff, null, "x", null, EventCategory.Skilling,
            Now.AddHours(1), Now.AddDays(1), [], null));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }

    [Fact]
    public async Task Advance_StartingAutoEnrollEvent_EnrollsActiveMembersOnly()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        await AddMemberAsync(11);
        var gone = await AddMemberAsync(12);
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRepository.SaveAsync(await DeactivateAsync(gone)));
        var id = await CreateEventAsync(staff);

        await Lifecycle().AdvanceAsync(Now);
        Assert.Equal(EventStatus.Upcoming, (await _store.GetAsync(id))!.Status);

        await Lifecycle().AdvanceAsync(Now.AddHours(2));

        Assert.Equal(EventStatus.Live, (await _store.GetAsync(id))!.Status);
        Assert.Equal(new[] { 10UL, 11UL }, (await _store.GetParticipantsAsync(id)).Select(p => p.UserId).Order().ToArray());
    }

    private async Task<RngHelpdesk.Domain.Users.User> DeactivateAsync(ulong id)
    {
        var user = await _fixture.UserRepository.GetByIdAsync(id);
        user.Deactivate(TestUsers.DefaultActingUserId);
        return user;
    }

    [Fact]
    public async Task Save_AutoEnrollEvent_EnrollsActiveMembersImmediately()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        await AddMemberAsync(11);

        var id = await CreateEventAsync(staff);

        Assert.Equal(2, (await _store.GetParticipantsAsync(id)).Count);
    }

    [Fact]
    public async Task Advance_OptInEvent_StartsWithNobodyEnrolled()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        var id = await CreateEventAsync(staff, autoEnroll: false);

        await Lifecycle().AdvanceAsync(Now.AddHours(2));

        Assert.Empty(await _store.GetParticipantsAsync(id));
    }

    [Fact]
    public async Task Enroll_OptInMember_JoinsAndLeaves()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        var member = await AddMemberAsync(11);
        var id = await CreateEventAsync(staff, autoEnroll: false);

        var joined = await new EnrollInEventHandler(_store, _fixture.UserSummaryProjection, _clock)
            .Handle(new EnrollInEventCommand(member, id));
        Assert.True(joined.Success, joined.Error);
        Assert.Single(await _store.GetParticipantsAsync(id));

        var left = await new LeaveEventHandler(_store).Handle(new LeaveEventCommand(member, id));
        Assert.True(left.Success);
        Assert.Empty(await _store.GetParticipantsAsync(id));
    }

    [Fact]
    public async Task Advance_AfterEnd_WaitsInFinalizingWithoutData_ThenAwardsPointsOnce()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        var a = await AddMemberAsync(11);
        var b = await AddMemberAsync(12);
        var c = await AddMemberAsync(13);
        var id = await CreateEventAsync(staff);
        var end = Now.AddDays(2);

        await Lifecycle().AdvanceAsync(end);
        Assert.Equal(EventStatus.Finalizing, (await _store.GetAsync(id))!.Status);
        Assert.Equal(0, _fixture.UserSummaryProjection.GetByIdAsync(a).Result!.ClanPoints);

        _source.Data = new EventFinalData([
            new ParticipantProgress(a, 5_000, null),
            new ParticipantProgress(b, 9_000, null),
            new ParticipantProgress(c, 50, null)]);

        await Lifecycle().AdvanceAsync(end);
        await Lifecycle().AdvanceAsync(end.AddMinutes(1));

        Assert.Equal(EventStatus.Completed, (await _store.GetAsync(id))!.Status);
        Assert.Equal(30, (await _fixture.UserSummaryProjection.GetByIdAsync(a))!.ClanPoints); // 2nd: 10 + 20
        Assert.Equal(40, (await _fixture.UserSummaryProjection.GetByIdAsync(b))!.ClanPoints); // 1st: 10 + 30
        Assert.Equal(0, (await _fixture.UserSummaryProjection.GetByIdAsync(c))!.ClanPoints);  // below minimum gain

        // Exactly one notice per award, none for the member who earned nothing, and none on the repeat tick.
        Assert.Equal(new[] { (a, 30), (b, 40) }, _notifier.Sent.Select(s => (s.UserId, s.Points)).OrderBy(s => s.UserId).ToArray());
    }

    [Fact]
    public async Task Cancel_AwardsNothing_AndStopsTheLifecycle()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        var a = await AddMemberAsync(11);
        var id = await CreateEventAsync(staff);
        await Lifecycle().AdvanceAsync(Now.AddHours(2));

        var cancelled = await new CancelEventHandler(_store, _fixture.UserSummaryProjection).Handle(new CancelEventCommand(staff, id));
        Assert.True(cancelled.Success, cancelled.Error);

        _source.Data = new EventFinalData([new ParticipantProgress(a, 9_000, null)]);
        await Lifecycle().AdvanceAsync(Now.AddDays(3));

        Assert.Equal(EventStatus.Cancelled, (await _store.GetAsync(id))!.Status);
        Assert.Equal(0, (await _fixture.UserSummaryProjection.GetByIdAsync(a))!.ClanPoints);
    }

    [Fact]
    public async Task Detail_ShowsPlacesAfterCompletion()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        var a = await AddMemberAsync(11);
        var id = await CreateEventAsync(staff);
        _source.Data = new EventFinalData([new ParticipantProgress(a, 9_000, null)]);
        await Lifecycle().AdvanceAsync(Now.AddDays(2));

        var detail = await new GetEventHandler(_store, _fixture.UserSummaryProjection, new InMemoryWomCompetitionStore()).Handle(new GetEventQuery(a, id));

        Assert.True(detail.Success);
        Assert.True(detail.Value!.Event.Enrolled);
        Assert.Equal(1, detail.Value.Participants.First(p => p.UserId == a).Place);
    }
}
