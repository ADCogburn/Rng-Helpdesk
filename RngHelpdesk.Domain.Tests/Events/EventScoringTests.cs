using RngHelpdesk.Domain.Events;

namespace RngHelpdesk.Domain.Tests.Events;

public class EventScoringTests
{
    private static readonly EventPoints Points = EventPoints.Default; // 10 participation, 10/20/30
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static ParticipantProgress P(ulong id, long gain, int? reachedAfterMinutes = null) =>
        new(id, gain, reachedAfterMinutes is null ? null : T0.AddMinutes(reachedAfterMinutes.Value));

    [Fact]
    public void Timed_PlacesByGain_AndAddsBonuses()
    {
        var results = EventScoring.Score(null, 100, Points, [P(1, 500), P(2, 900), P(3, 700), P(4, 200)]);

        Assert.Equal([2UL, 3, 1, 4], results.Select(r => r.UserId));
        Assert.Equal([1, 2, 3, 4], results.Select(r => r.Place!.Value));
        Assert.Equal([40, 30, 20, 10], results.Select(r => r.Points));
    }

    [Fact]
    public void Ties_ShareThePlace_AndTheNextPlaceIsSkipped()
    {
        var results = EventScoring.Score(null, 1, Points, [P(1, 900), P(2, 900), P(3, 500), P(4, 400)]);

        Assert.Equal([1, 1, 3, 4], results.Select(r => r.Place!.Value));
        Assert.Equal([40, 40, 20, 10], results.Select(r => r.Points));
    }

    [Fact]
    public void BelowTheMinimumGain_EarnsNothingAndDoesNotPlace()
    {
        var results = EventScoring.Score(null, 100, Points, [P(1, 99), P(2, 100), P(3, 0)]);

        Assert.Equal(2UL, results[0].UserId);
        Assert.Equal(1, results[0].Place);
        Assert.All(results.Skip(1), r =>
        {
            Assert.Null(r.Place);
            Assert.Equal(0, r.Points);
        });
    }

    [Fact]
    public void Race_ReachingTheTargetBeatsGain_AndEarlierBeatsLater()
    {
        // 2 reached first, 3 reached later with a bigger total, 1 never reached but has the most gain.
        var results = EventScoring.Score(1_000, 1, Points, [P(1, 5_000), P(2, 1_000, 10), P(3, 2_000, 30)]);

        Assert.Equal([2UL, 3, 1], results.Select(r => r.UserId));
        Assert.Equal([1, 2, 3], results.Select(r => r.Place!.Value));
    }

    [Fact]
    public void Race_SameMomentReachingTheTarget_Ties()
    {
        var results = EventScoring.Score(1_000, 1, Points, [P(1, 1_000, 5), P(2, 1_000, 5), P(3, 1_000, 9)]);

        Assert.Equal([1, 1, 3], results.Select(r => r.Place!.Value));
    }

    [Fact]
    public void Race_ReachingTheTargetQualifiesEvenBelowTheMinimumGain()
    {
        var results = EventScoring.Score(50, 1_000, Points, [P(1, 50, 1)]);

        Assert.Equal(1, results[0].Place);
    }

    [Fact]
    public void BonusesOnlyForTheTopThree()
    {
        var results = EventScoring.Score(null, 1, Points, [P(1, 5), P(2, 4), P(3, 3), P(4, 2)]);

        Assert.Equal(10, results[3].Points);
    }
}
