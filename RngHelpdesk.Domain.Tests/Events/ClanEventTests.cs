using RngHelpdesk.Domain.Common;
using RngHelpdesk.Domain.Events;

namespace RngHelpdesk.Domain.Tests.Events;

public class ClanEventTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static ClanEvent Make(EventCategory category = EventCategory.Skilling, long? target = null,
        long? minimumGain = null, DateTimeOffset? start = null, DateTimeOffset? end = null) =>
        ClanEvent.Create(1, "Cooking week", "desc", category, start ?? Now.AddDays(1), end ?? Now.AddDays(8),
            ["Cooking"], target, true, minimumGain, null, Now);

    [Fact]
    public void Create_UsesDefaults()
    {
        var e = Make(EventCategory.Bossing);

        Assert.Equal(EventStatus.Upcoming, e.Status);
        Assert.Equal(EventPoints.Default, e.Points);
        Assert.Equal(ClanEvent.DefaultMinimumGain(EventCategory.Bossing), e.MinimumGain);
    }

    [Fact]
    public void Create_RejectsTargetOutsideXpRace() =>
        Assert.Throws<DomainException>(() => Make(EventCategory.Skilling, target: 1_000_000));

    [Fact]
    public void Create_RejectsEndBeforeStart_AndPastEnd()
    {
        Assert.Throws<DomainException>(() => Make(start: Now.AddDays(2), end: Now.AddDays(1)));
        Assert.Throws<DomainException>(() => Make(start: Now.AddDays(-3), end: Now.AddDays(-2)));
    }

    [Fact]
    public void Create_RejectsBlankNameAndNoMetrics()
    {
        Assert.Throws<DomainException>(() => ClanEvent.Create(1, " ", null, EventCategory.Skilling, Now, Now.AddDays(1), ["Cooking"], null, true, null, null, Now));
        Assert.Throws<DomainException>(() => ClanEvent.Create(1, "x", null, EventCategory.Skilling, Now, Now.AddDays(1), [], null, true, null, null, Now));
    }

    [Fact]
    public void Create_RejectsNegativePoints() =>
        Assert.Throws<DomainException>(() => ClanEvent.Create(1, "x", null, EventCategory.Skilling, Now, Now.AddDays(1),
            ["Cooking"], null, true, null, new EventPoints(-1, 0, 0, 0), Now));

    [Fact]
    public void Lifecycle_MovesUpcomingLiveFinalizingCompleted()
    {
        var e = Make();

        Assert.False(e.Start(Now));
        Assert.True(e.Start(e.StartUtc));
        Assert.False(e.BeginFinalizing(e.EndUtc.AddSeconds(-1)));
        Assert.True(e.BeginFinalizing(e.EndUtc));
        Assert.Equal(EventStatus.Finalizing, e.Status);
        e.Complete();
        Assert.Equal(EventStatus.Completed, e.Status);
    }

    [Fact]
    public void Complete_RequiresFinalizing() => Assert.Throws<DomainException>(() => Make().Complete());

    [Fact]
    public void Cancel_WorksUntilCompleted()
    {
        var e = Make();
        e.Cancel();

        Assert.Equal(EventStatus.Cancelled, e.Status);
        Assert.Throws<DomainException>(e.Cancel);
    }

    [Fact]
    public void Update_LiveEvent_KeepsStartMetricsAndTarget()
    {
        var e = Make(EventCategory.XpRace, target: 1_000_000);
        e.Start(e.StartUtc);

        e.Update("New name", "d", Now.AddYears(5), e.EndUtc.AddDays(1), ["Fishing"], 5, false, 7, new EventPoints(1, 2, 3, 4), e.StartUtc);

        Assert.Equal("New name", e.Name);
        Assert.Equal(["Cooking"], e.Metrics);
        Assert.Equal(1_000_000, e.TargetAmount);
        Assert.Equal(Now.AddDays(1), e.StartUtc);
        Assert.True(e.AutoEnroll);
        Assert.Equal(7, e.MinimumGain);
    }

    [Fact]
    public void Update_FinalizingEvent_IsRejected()
    {
        var e = Make();
        e.Start(e.StartUtc);
        e.BeginFinalizing(e.EndUtc);

        Assert.Throws<DomainException>(() => e.Update("n", null, e.StartUtc, e.EndUtc.AddDays(1), ["Cooking"], null, true, null, null, e.EndUtc));
    }
}
