using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Events;

internal static class EventViews
{
    public static EventView ToView(ClanEvent e, IReadOnlyList<EventParticipant> participants, ulong viewerId, IReadOnlyList<WomLink>? links = null) => new(
        e.Id, e.Name, e.Description, e.Category, e.StartUtc, e.EndUtc, e.Metrics, e.TargetAmount, e.AutoEnroll,
        e.MinimumGain, new EventPointsBody(e.Points.Participation, e.Points.Third, e.Points.Second, e.Points.First),
        e.Status, participants.Count, participants.Any(p => p.UserId == viewerId),
        links?.FirstOrDefault(l => l.DeletedUtc is null && l.LastError is not null)?.LastError);
}

/// <summary>Every event, newest start first. For signed-in members.</summary>
public sealed class GetEventsHandler(IClanEventStore store, IWomCompetitionStore wom) : IQueryHandler<GetEventsQuery, GetEventsResponse>
{
    public async Task<QueryResult<GetEventsResponse>> Handle(GetEventsQuery query, CancellationToken cancellationToken = default)
    {
        var events = await store.ListAsync(cancellationToken);
        var views = new List<EventView>();

        foreach (var e in events)
            views.Add(EventViews.ToView(e, await store.GetParticipantsAsync(e.Id, cancellationToken), query.ViewerId, await wom.ListAsync(e.Id, cancellationToken)));

        return QueryResult<GetEventsResponse>.Ok(new GetEventsResponse(views));
    }
}

/// <summary>One event with its participants and, once final, places and points.</summary>
public sealed class GetEventHandler(IClanEventStore store, IUserSummaryReadStore users, IWomCompetitionStore wom) : IQueryHandler<GetEventQuery, EventDetailView>
{
    public async Task<QueryResult<EventDetailView>> Handle(GetEventQuery query, CancellationToken cancellationToken = default)
    {
        var e = await store.GetAsync(query.EventId, cancellationToken);

        if (e is null)
            return QueryResult<EventDetailView>.NotFound($"Event {query.EventId} was not found.");

        var participants = await store.GetParticipantsAsync(e.Id, cancellationToken);
        var rows = new List<EventParticipantView>();

        foreach (var p in participants)
        {
            var member = await users.GetByIdAsync(p.UserId, cancellationToken);
            rows.Add(new EventParticipantView(p.UserId, member?.RunescapeAccounts.FirstOrDefault()?.Username, p.Gain, p.Place, p.PointsAwarded));
        }

        // Placed members first, in place order, then the rest by gain.
        var ordered = rows.OrderBy(r => r.Place ?? int.MaxValue).ThenByDescending(r => r.Gain ?? 0).ToList();
        return QueryResult<EventDetailView>.Ok(new EventDetailView(EventViews.ToView(e, participants, query.ViewerId, await wom.ListAsync(e.Id, cancellationToken)), ordered));
    }
}
