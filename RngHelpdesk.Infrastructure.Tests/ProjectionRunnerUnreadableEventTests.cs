using RngHelpdesk.Domain.Common;
using RngHelpdesk.Domain.Users.Events;
using RngHelpdesk.Infrastructure.Common;
using RngHelpdesk.Infrastructure.Persistence.EventStore;
using RngHelpdesk.Infrastructure.Persistence.Projections;

namespace RngHelpdesk.Infrastructure.Tests;

public sealed class ProjectionRunnerUnreadableEventTests
{
    [Fact]
    public async Task RunAsync_UnreadableEvent_IsSkippedAndLogged_OtherEventsStillProjected()
    {
        var registry = EventStoreRegistration.CreateRegistry();
        var typeName = registry.GetName(typeof(UserDeactivatedEvent));

        StoredEvent Stored(long position, ulong id, string payload) =>
            new(position, "User", id, 1, typeName, 1, DateTimeOffset.UtcNow, payload, "{}");

        var good1 = UserDeactivatedEvent.Create(actingUserId: 1, userId: 10);
        var good2 = UserDeactivatedEvent.Create(actingUserId: 1, userId: 30);
        var events = new List<StoredEvent>
        {
            Stored(1, 10, System.Text.Json.JsonSerializer.Serialize(good1)),
            Stored(2, 20, "{\"not\":\"an event\""), // malformed JSON
            new(3, "User", 25, 1, "NoSuchEventType", 1, DateTimeOffset.UtcNow, "{}", "{}"),
            Stored(4, 30, System.Text.Json.JsonSerializer.Serialize(good2)),
        };

        var recording = new RecordingProjection();
        var unreadable = new List<long>();
        var runner = new ProjectionRunner(
            new FakeEventStore(events), registry, new FakeCheckpoints(), new object[] { recording },
            onUnreadableEvent: (stored, _) => unreadable.Add(stored.GlobalPosition));

        await runner.RunAsync();

        Assert.Equal(new ulong[] { 10, 30 }, recording.Received);
        Assert.Equal(new long[] { 2, 3 }, unreadable);
    }

    private sealed class RecordingProjection : IProjectionHandler<UserDeactivatedEvent>, IProjectionState
    {
        public List<ulong> Received { get; } = new();
        public bool IsEmpty => true;
        public void Project(UserDeactivatedEvent @event) => Received.Add(@event.UserId);
    }

    private sealed class FakeCheckpoints : IProjectionCheckpointStore
    {
        public Task<long> GetLastPositionAsync(string projectionName) => Task.FromResult(0L);
        public Task SavePositionAsync(string projectionName, long position) => Task.CompletedTask;
    }

    private sealed class FakeEventStore(IReadOnlyList<StoredEvent> events) : IEventStore
    {
        public Task<IReadOnlyList<StoredEvent>> LoadFromPositionAsync(long globalPosition, CancellationToken ct = default) =>
            Task.FromResult(events);
        public Task<IReadOnlyList<StoredEvent>> LoadStreamAsync(string streamType, ulong streamId, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task AppendAsync(string streamType, ulong streamId, int expectedVersion, IReadOnlyList<IEvent> events, EventStoreMetadata metadata, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<bool> HasAnyStreamsAsync(string streamType, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
