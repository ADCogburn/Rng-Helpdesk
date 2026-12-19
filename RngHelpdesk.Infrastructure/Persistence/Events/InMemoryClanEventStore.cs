using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;

namespace RngHelpdesk.Infrastructure.Persistence.Events;

/// <summary>In-memory event store, for tests.</summary>
public sealed class InMemoryClanEventStore : IClanEventStore
{
    private readonly Dictionary<long, ClanEvent> _events = [];
    private readonly Dictionary<(long Event, ulong User), EventParticipant> _participants = [];
    private long _nextId = 1;

    public Task<ClanEvent> AddAsync(ClanEvent e, CancellationToken ct = default)
    {
        var stored = Copy(_nextId++, e);
        _events[stored.Id] = stored;
        return Task.FromResult(Copy(stored.Id, stored));
    }

    public Task<ClanEvent?> GetAsync(long id, CancellationToken ct = default) =>
        Task.FromResult(_events.TryGetValue(id, out var e) ? Copy(id, e) : null);

    public Task<IReadOnlyList<ClanEvent>> ListAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ClanEvent>>(_events.Values.OrderByDescending(e => e.StartUtc).Select(e => Copy(e.Id, e)).ToList());

    public Task<IReadOnlyList<ClanEvent>> ListOpenAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ClanEvent>>(_events.Values
            .Where(e => e.Status is EventStatus.Upcoming or EventStatus.Live or EventStatus.Finalizing)
            .OrderBy(e => e.StartUtc).Select(e => Copy(e.Id, e)).ToList());

    public Task SaveAsync(ClanEvent e, CancellationToken ct = default)
    {
        _events[e.Id] = Copy(e.Id, e);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EventParticipant>> GetParticipantsAsync(long eventId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<EventParticipant>>(_participants.Where(p => p.Key.Event == eventId)
            .Select(p => p.Value).OrderBy(p => p.EnrolledUtc).ThenBy(p => p.UserId).ToList());

    public Task EnrollAsync(long eventId, IReadOnlyCollection<ulong> userIds, DateTimeOffset now, CancellationToken ct = default)
    {
        foreach (var id in userIds)
            _participants.TryAdd((eventId, id), new EventParticipant(id, now, null, null, null, 0, null, false));
        return Task.CompletedTask;
    }

    public Task<bool> UnenrollAsync(long eventId, ulong userId, CancellationToken ct = default) =>
        Task.FromResult(_participants.Remove((eventId, userId)));

    public Task SaveResultsAsync(long eventId, IReadOnlyCollection<ParticipantResult> results, CancellationToken ct = default)
    {
        foreach (var r in results)
        {
            if (_participants.TryGetValue((eventId, r.UserId), out var p) && !p.HasResult)
                _participants[(eventId, r.UserId)] = p with
                {
                    HasResult = true, Gain = r.Gain, ReachedTargetUtc = r.ReachedTargetUtc, Place = r.Place, PointsAwarded = r.Points
                };
        }

        return Task.CompletedTask;
    }

    public Task MarkPointsAppliedAsync(long eventId, ulong userId, DateTimeOffset now, CancellationToken ct = default)
    {
        if (_participants.TryGetValue((eventId, userId), out var p))
            _participants[(eventId, userId)] = p with { PointsAppliedUtc = now };
        return Task.CompletedTask;
    }

    private static ClanEvent Copy(long id, ClanEvent e) => ClanEvent.Restore(id, e.Name, e.Description, e.Category,
        e.StartUtc, e.EndUtc, e.Metrics, e.TargetAmount, e.AutoEnroll, e.MinimumGain, e.Points, e.Status, e.CreatedBy, e.CreatedUtc);
}
