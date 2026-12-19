using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Persistence.Events;
using RngHelpdesk.Operations.Events;

namespace RngHelpdesk.Operations.Tests.Events;

public class DiscordEventSyncTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryClanEventStore _events = new();
    private readonly InMemoryDiscordEventLinkStore _links = new();
    private readonly FakeDiscord _discord = new();
    private readonly InMemoryWomCompetitionStore _wom = new();

    private sealed class FakeDiscord : IDiscordEventClient
    {
        public bool IsConfigured { get; set; } = true;
        public List<string> Locations { get; } = [];
        public bool Down { get; set; }
        public List<string> Calls { get; } = [];

        private void Check()
        {
            if (Down) throw new DiscordEventException("down");
        }

        public Task<string> CreateScheduledEventAsync(DiscordScheduledEventSpec spec, CancellationToken ct = default)
        {
            Check();
            Calls.Add($"create:{spec.Name}");
            Locations.Add(spec.Location);
            return Task.FromResult("sched1");
        }

        public Task EditScheduledEventAsync(string id, DiscordScheduledEventSpec spec, CancellationToken ct = default)
        {
            Check();
            Calls.Add($"edit:{id}:{spec.Name}");
            return Task.CompletedTask;
        }

        public Task DeleteScheduledEventAsync(string id, CancellationToken ct = default)
        {
            Check();
            Calls.Add($"delete:{id}");
            return Task.CompletedTask;
        }
    }

    private DiscordEventSync Sync() => new(_events, _links, _discord, _wom);

    private async Task<ClanEvent> AddEventAsync(string name = "Cooking week") =>
        await _events.AddAsync(ClanEvent.Create(1, name, null, EventCategory.Skilling, Now.AddHours(1), Now.AddDays(1), ["Cooking"], null, true, 100, null, Now));

    [Fact]
    public async Task Sync_NotConfigured_DoesNothing()
    {
        _discord.IsConfigured = false;
        await AddEventAsync();

        await Sync().SyncAllAsync(Now);

        Assert.Empty(_discord.Calls);
    }

    [Fact]
    public async Task Sync_UpcomingEvent_CreatesScheduledEventOnceAndEditsOnChange()
    {
        var ev = await AddEventAsync();

        await Sync().SyncAllAsync(Now);
        await Sync().SyncAllAsync(Now.AddMinutes(1));
        ev.Update("Fishing week", null, ev.StartUtc, ev.EndUtc, ["Cooking"], null, true, 100, null, Now);
        await _events.SaveAsync(ev);
        await Sync().SyncAllAsync(Now.AddMinutes(2));

        Assert.Equal(["create:Cooking week", "edit:sched1:Fishing week"], _discord.Calls);
    }

    [Fact]
    public async Task Sync_Cancelled_DeletesScheduledEventOnce()
    {
        var ev = await AddEventAsync();
        await Sync().SyncAllAsync(Now);

        ev.Cancel();
        await _events.SaveAsync(ev);
        await Sync().SyncAllAsync(Now.AddMinutes(1));
        await Sync().SyncAllAsync(Now.AddMinutes(2));

        Assert.Equal(["create:Cooking week", "delete:sched1"], _discord.Calls);
    }

    [Fact]
    public async Task Sync_Failure_IsRetriedAfterFiveMinutes()
    {
        await AddEventAsync();
        _discord.Down = true;

        await Sync().SyncAllAsync(Now);
        _discord.Down = false;
        await Sync().SyncAllAsync(Now.AddMinutes(1));
        Assert.Empty(_discord.Calls);

        await Sync().SyncAllAsync(Now.AddMinutes(6));
        Assert.Equal(["create:Cooking week"], _discord.Calls);
        Assert.Null((await _links.GetAsync(1))!.LastError);
    }

    [Fact]
    public async Task Sync_CardLocationLinksTheWomCompetitionWhenThereIsOne()
    {
        var ev = await AddEventAsync();
        await _wom.SaveAsync(new WomLink(ev.Id, "cooking", 143064, "code", null, null, null, null));

        await Sync().SyncAllAsync(Now);

        Assert.Equal(["https://wiseoldman.net/competitions/143064"], _discord.Locations);
    }

    [Fact]
    public async Task Sync_Completed_LeavesCardAloneAndStopsTracking()
    {
        var ev = await AddEventAsync();
        await Sync().SyncAllAsync(Now);
        ev.Start(ev.StartUtc);
        ev.BeginFinalizing(ev.EndUtc);
        ev.Complete();
        await _events.SaveAsync(ev);

        await Sync().SyncAllAsync(ev.EndUtc);

        Assert.Equal(["create:Cooking week"], _discord.Calls);
        Assert.Empty(await _links.ListUnfinishedEventIdsAsync());
    }
}
