using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Domain.Users;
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

    private sealed class FakeDiscord : IDiscordEventClient
    {
        public bool IsConfigured { get; set; } = true;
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

        public Task PostAnnouncementAsync(string content, CancellationToken ct = default)
        {
            Check();
            Calls.Add($"post:{content}");
            return Task.CompletedTask;
        }
    }

    private DiscordEventSync Sync() => new(_events, _links, _discord, _fixture.UserSummaryProjection);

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
    public async Task Sync_LiveEvent_PostsStartOnce()
    {
        var ev = await AddEventAsync();
        await Sync().SyncAllAsync(Now);
        ev.Start(Now.AddHours(1));
        await _events.SaveAsync(ev);

        await Sync().SyncAllAsync(Now.AddHours(1));
        await Sync().SyncAllAsync(Now.AddHours(2));

        Assert.Single(_discord.Calls, c => c.StartsWith("post:") && c.Contains("has started"));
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
    public async Task Sync_Completed_PostsWinnersOnce()
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(10, "user10"), [new RunescapeAccount("Alpha")]);
        var ev = await AddEventAsync();
        await _events.EnrollAsync(ev.Id, [10], Now);
        await Sync().SyncAllAsync(Now);

        var end = ev.EndUtc;
        ev.Start(ev.StartUtc);
        ev.BeginFinalizing(end);
        await _events.SaveResultsAsync(ev.Id, [new ParticipantResult(10, 500_000, null, 1, 25)]);
        ev.Complete();
        await _events.SaveAsync(ev);

        await Sync().SyncAllAsync(end);
        await Sync().SyncAllAsync(end.AddMinutes(1));

        var post = Assert.Single(_discord.Calls, c => c.StartsWith("post:") && c.Contains("is over"));
        Assert.Contains("Alpha", post);
        Assert.Contains("+25 points", post);
    }

    [Fact]
    public async Task Sync_CompletedWithoutEarlierLink_PostsNothing()
    {
        var ev = await AddEventAsync();
        ev.Start(ev.StartUtc);
        ev.BeginFinalizing(ev.EndUtc);
        ev.Complete();
        await _events.SaveAsync(ev);

        await Sync().SyncAllAsync(ev.EndUtc);

        Assert.Empty(_discord.Calls);
    }
}
