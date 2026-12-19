using Microsoft.Extensions.Caching.Memory;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Persistence.Events;
using RngHelpdesk.Operations.Events;
using RngHelpdesk.Operations.Public;

namespace RngHelpdesk.Operations.Tests.Events;

public class PublicCurrentEventTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryClanEventStore _store = new();
    private readonly FakeSource _source = new();
    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());

    private sealed class FakeSource : IEventProgressSource
    {
        public EventFinalData? Data { get; set; }
        public int Calls { get; private set; }
        public Task<EventFinalData?> GetFinalDataAsync(ClanEvent e, IReadOnlyCollection<ulong> ids, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(Data);
        }
    }

    private GetPublicCurrentEventHandler Handler() => new(_store, _source, _fixture.UserSummaryProjection, _cache);

    private async Task<ulong> AddMemberAsync(ulong id, AppRole role = AppRole.Member)
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(id, $"user{id}"), [new RngHelpdesk.Domain.Users.RunescapeAccount($"rsn{id}")]);

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));

        return id;
    }

    private async Task<long> LiveEventAsync(ulong staff, string name, DateTimeOffset end)
    {
        var result = await new SaveEventHandler(_store, _fixture.UserSummaryProjection, new FixedClock(Now))
            .Handle(new SaveEventCommand(staff, null, name, null, EventCategory.Skilling, Now.AddHours(1), end, ["Cooking"], null, true, 100, null));
        Assert.True(result.Success, result.Error);
        await new EventLifecycle(_store, _source, _fixture.UserSummaryProjection, _fixture.UserRepository, _fixture.EventDispatcher)
            .AdvanceAsync(Now.AddHours(2));
        return result.Value;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task NothingLive_ReturnsNoEvent()
    {
        var result = await Handler().Handle(new GetPublicCurrentEventQuery());

        Assert.True(result.Success);
        Assert.Null(result.Value!.Event);
    }

    [Fact]
    public async Task SeveralLive_PicksTheOneEndingSoonest_AndRanksTopThree()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        var a = await AddMemberAsync(11);
        var b = await AddMemberAsync(12);
        var c = await AddMemberAsync(13);
        var d = await AddMemberAsync(14);
        await LiveEventAsync(staff, "Later", Now.AddDays(5));
        var soon = await LiveEventAsync(staff, "Soon", Now.AddDays(1));
        _source.Data = new EventFinalData([
            new ParticipantProgress(a, 500, null), new ParticipantProgress(b, 900, null),
            new ParticipantProgress(c, 700, null), new ParticipantProgress(d, 300, null)]);

        var view = (await Handler().Handle(new GetPublicCurrentEventQuery())).Value!.Event!;

        Assert.Equal(soon, view.Id);
        Assert.Equal(new long[] { 900, 700, 500 }, view.Standings.Select(s => s.Gain).ToArray());
        Assert.Equal(new[] { 1, 2, 3 }, view.Standings.Select(s => s.Place).ToArray());
        Assert.Equal("rsn12", view.Standings[0].Rsn);
    }

    [Fact]
    public async Task NoData_ReturnsEventWithEmptyStandings_AndStandingsAreCached()
    {
        var staff = await AddMemberAsync(10, AppRole.Administrator);
        await LiveEventAsync(staff, "Soon", Now.AddDays(1));

        var first = (await Handler().Handle(new GetPublicCurrentEventQuery())).Value!.Event!;
        await Handler().Handle(new GetPublicCurrentEventQuery());

        Assert.Empty(first.Standings);
        Assert.Equal(1, _source.Calls);
    }
}
