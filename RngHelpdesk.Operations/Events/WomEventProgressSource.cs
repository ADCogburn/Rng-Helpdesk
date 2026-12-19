using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Events;

/// <summary>
/// Final numbers of an event from its Wise Old Man competitions: each member's gain across all their RSNs and
/// metrics. For a race with a target, the moment their gain first reached it is found in the player snapshots.
/// Returns null (the event stays Finalizing) while Wise Old Man is unreachable or the event was never pushed.
/// </summary>
public sealed class WomEventProgressSource(IWomClient wom, IWomCompetitionStore links, IUserSummaryReadStore users)
    : IEventProgressSource
{
    public async Task<EventFinalData?> GetFinalDataAsync(ClanEvent ev, IReadOnlyCollection<ulong> participantIds, CancellationToken ct = default)
    {
        var metrics = ev.Metrics.Select(WomMetrics.Normalize).Where(m => m.Length > 0).Distinct().ToList();
        var active = (await links.ListAsync(ev.Id, ct)).Where(l => l.DeletedUtc is null && l.WomId is not null).ToList();

        // Without a competition for every metric the numbers would be incomplete.
        if (metrics.Count == 0 || metrics.Any(m => active.All(l => l.Metric != m)))
            return null;

        try
        {
            var owners = new Dictionary<string, (ulong UserId, string Rsn)>();

            foreach (var id in participantIds)
            {
                var member = await users.GetByIdAsync(id, ct);

                foreach (var account in member?.RunescapeAccounts ?? [])
                    owners[WomMetrics.NormalizeUsername(account.Username)] = (id, account.Username);
            }

            var gains = new Dictionary<ulong, long>();
            var series = new Dictionary<ulong, List<(string Rsn, string Metric)>>();

            foreach (var link in active.Where(l => metrics.Contains(l.Metric)))
            {
                foreach (var p in await wom.GetParticipationsAsync(link.WomId!.Value, ct))
                {
                    if (!owners.TryGetValue(WomMetrics.NormalizeUsername(p.Username), out var owner) || p.Gained <= 0)
                        continue;

                    gains[owner.UserId] = gains.GetValueOrDefault(owner.UserId) + p.Gained;
                    series.TryAdd(owner.UserId, []);
                    series[owner.UserId].Add((owner.Rsn, link.Metric));
                }
            }

            var progress = new List<ParticipantProgress>();

            foreach (var (userId, gain) in gains)
            {
                DateTimeOffset? reached = null;

                if (ev.TargetAmount is { } target && gain >= target)
                    reached = await ReachedAtAsync(ev, target, series[userId], ct);

                progress.Add(new ParticipantProgress(userId, gain, reached));
            }

            return new EventFinalData(progress);
        }
        catch (WomException)
        {
            return null;
        }
    }

    /// <summary>The first snapshot at which the summed gain over all the member's series reached the target.</summary>
    private async Task<DateTimeOffset?> ReachedAtAsync(ClanEvent ev, long target, List<(string Rsn, string Metric)> series, CancellationToken ct)
    {
        var points = new List<(DateTimeOffset At, int Series, long Gain)>();

        for (var i = 0; i < series.Count; i++)
        {
            var timeline = await wom.GetTimelineAsync(series[i].Rsn, series[i].Metric, ev.StartUtc, ev.EndUtc, ct);

            if (timeline.Count == 0)
                continue;

            var baseline = timeline.OrderBy(t => t.At).First().Value;
            points.AddRange(timeline.Select(t => (t.At, i, Math.Max(0, t.Value - baseline))));
        }

        var latest = new long[series.Count];

        foreach (var point in points.OrderBy(p => p.At))
        {
            latest[point.Series] = point.Gain;

            if (latest.Sum() >= target)
                return point.At;
        }

        return ev.EndUtc;
    }
}
