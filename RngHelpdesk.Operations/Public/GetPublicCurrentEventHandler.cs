using Microsoft.Extensions.Caching.Memory;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Public;

/// <summary>
/// The landing page's current event: the live event that ends soonest, with its top three by current gain.
/// Standings come from the same source as final results and are cached briefly so page views do not
/// each call Wise Old Man.
/// </summary>
public sealed class GetPublicCurrentEventHandler(
    IClanEventStore events, IEventProgressSource progress, IUserSummaryReadStore users, IMemoryCache cache)
    : IQueryHandler<GetPublicCurrentEventQuery, GetPublicCurrentEventResponse>
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(60);

    public async Task<QueryResult<GetPublicCurrentEventResponse>> Handle(
        GetPublicCurrentEventQuery query, CancellationToken cancellationToken = default)
    {
        var live = (await events.ListOpenAsync(cancellationToken))
            .Where(e => e.Status == EventStatus.Live)
            .OrderBy(e => e.EndUtc)
            .ThenBy(e => e.Id)
            .FirstOrDefault();

        if (live is null)
            return QueryResult<GetPublicCurrentEventResponse>.Ok(new GetPublicCurrentEventResponse());

        var standings = await cache.GetOrCreateAsync($"public-current-event-{live.Id}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            return await StandingsAsync(live, cancellationToken);
        }) ?? [];

        return QueryResult<GetPublicCurrentEventResponse>.Ok(new GetPublicCurrentEventResponse
        {
            Event = new PublicCurrentEvent(live.Id, live.Name, live.Category, live.Metrics, live.TargetAmount,
                live.StartUtc, live.EndUtc, standings)
        });
    }

    private async Task<IReadOnlyList<PublicEventStanding>> StandingsAsync(ClanEvent live, CancellationToken ct)
    {
        var participants = await events.GetParticipantsAsync(live.Id, ct);
        var data = await progress.GetFinalDataAsync(live, participants.Select(p => p.UserId).ToList(), ct);

        if (data is null)
            return [];

        var scored = EventScoring.Score(live.TargetAmount, 0, live.Points, data.Progress)
            .Where(r => r.Place is <= 3)
            .OrderBy(r => r.Place)
            .Take(3);

        var rows = new List<PublicEventStanding>();

        foreach (var r in scored)
        {
            var member = await users.GetByIdAsync(r.UserId, ct);

            if (member?.RunescapeAccounts.FirstOrDefault()?.Username is { } rsn)
                rows.Add(new PublicEventStanding(r.Place!.Value, rsn, r.Gain));
        }

        return rows;
    }
}
