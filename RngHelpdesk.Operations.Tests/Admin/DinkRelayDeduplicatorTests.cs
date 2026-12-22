using RngHelpdesk.Operations.Dink;

namespace RngHelpdesk.Operations.Tests.Admin;

public class DinkRelayDeduplicatorTests
{
    private const string Key = "zezima|LOOT|abc";

    [Fact]
    public async Task RequestArrivingWhileTheFirstRelays_WaitsAndIsADuplicateWhenTheFirstSucceeds()
    {
        var dedupe = new DinkRelayDeduplicator();
        Assert.True(await dedupe.ShouldSendAsync(Key));

        var second = dedupe.ShouldSendAsync(Key);
        Assert.False(second.IsCompleted);

        dedupe.Complete(Key, relayed: true, clientGone: false);

        Assert.False(await second);
        // Answered normally, so a later identical drop is a new one.
        Assert.True(await dedupe.ShouldSendAsync(Key));
    }

    [Fact]
    public async Task RequestArrivingWhileTheFirstRelays_SendsItselfWhenTheFirstFails()
    {
        var dedupe = new DinkRelayDeduplicator();
        Assert.True(await dedupe.ShouldSendAsync(Key));

        var second = dedupe.ShouldSendAsync(Key);
        dedupe.Complete(Key, relayed: false, clientGone: true);

        Assert.True(await second);
    }

    [Fact]
    public async Task RelayForADisconnectedClient_MakesOneRetryADuplicate_ThenExpires()
    {
        var time = new TestClock();
        var dedupe = new DinkRelayDeduplicator(TimeSpan.FromMinutes(2), time);
        Assert.True(await dedupe.ShouldSendAsync(Key));
        dedupe.Complete(Key, relayed: true, clientGone: true);

        Assert.False(await dedupe.ShouldSendAsync(Key));
        Assert.True(await dedupe.ShouldSendAsync(Key));
        dedupe.Complete(Key, relayed: true, clientGone: true);

        time.Now += TimeSpan.FromMinutes(3);
        Assert.True(await dedupe.ShouldSendAsync(Key));
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 22, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
