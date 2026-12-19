namespace RngHelpdesk.Domain.Events;

/// <summary>
/// Turns final progress into places and points.
/// A member qualifies with at least the event's minimum gain, or by reaching the target.
/// Members who reached the target place first, in the order they reached it; everyone else places by gain.
/// Equal results share a place and the next place is skipped (1, 1, 3).
/// Qualified members earn the participation points, and places 1 to 3 add that place's bonus.
/// </summary>
public static class EventScoring
{
    public static IReadOnlyList<ParticipantResult> Score(
        long? target, long minimumGain, EventPoints points, IEnumerable<ParticipantProgress> progress)
    {
        var all = progress.ToList();
        var qualified = all.Where(p => Qualifies(p, target, minimumGain)).ToList();

        var ordered = qualified
            .OrderBy(p => p.ReachedTargetUtc is null ? 1 : 0)
            .ThenBy(p => p.ReachedTargetUtc ?? DateTimeOffset.MaxValue)
            .ThenByDescending(p => p.ReachedTargetUtc is null ? p.Gain : 0)
            .ThenBy(p => p.UserId)
            .ToList();

        var results = new List<ParticipantResult>();
        var place = 0;

        for (var i = 0; i < ordered.Count; i++)
        {
            var current = ordered[i];

            if (i == 0 || !SamePlace(ordered[i - 1], current))
                place = i + 1;

            results.Add(new ParticipantResult(current.UserId, current.Gain, current.ReachedTargetUtc, place,
                points.Participation + points.BonusFor(place)));
        }

        results.AddRange(all.Except(qualified)
            .OrderBy(p => p.UserId)
            .Select(p => new ParticipantResult(p.UserId, p.Gain, p.ReachedTargetUtc, null, 0)));

        return results;
    }

    private static bool Qualifies(ParticipantProgress p, long? target, long minimumGain) =>
        (target is not null && p.ReachedTargetUtc is not null) || (p.Gain > 0 && p.Gain >= minimumGain);

    private static bool SamePlace(ParticipantProgress a, ParticipantProgress b) =>
        a.ReachedTargetUtc is not null || b.ReachedTargetUtc is not null
            ? a.ReachedTargetUtc == b.ReachedTargetUtc
            : a.Gain == b.Gain;
}
