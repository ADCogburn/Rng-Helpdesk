using RngHelpdesk.Domain.Events;

namespace RngHelpdesk.Contracts.Events;

/// <summary>One member's place in an event: enrolled, and once the event is final, what they got.</summary>
public sealed record EventParticipant(
    ulong UserId,
    DateTimeOffset EnrolledUtc,
    long? Gain,
    DateTimeOffset? ReachedTargetUtc,
    int? Place,
    int PointsAwarded,
    DateTimeOffset? PointsAppliedUtc,
    bool HasResult);

/// <summary>Durable storage for clan events and their participants.</summary>
public interface IClanEventStore
{
    /// <summary>Stores a new event and returns it with its id.</summary>
    Task<ClanEvent> AddAsync(ClanEvent clanEvent, CancellationToken ct = default);
    Task<ClanEvent?> GetAsync(long id, CancellationToken ct = default);
    /// <summary>Every event, newest start first.</summary>
    Task<IReadOnlyList<ClanEvent>> ListAsync(CancellationToken ct = default);
    /// <summary>Events that are Upcoming, Live or Finalizing.</summary>
    Task<IReadOnlyList<ClanEvent>> ListOpenAsync(CancellationToken ct = default);
    Task SaveAsync(ClanEvent clanEvent, CancellationToken ct = default);

    Task<IReadOnlyList<EventParticipant>> GetParticipantsAsync(long eventId, CancellationToken ct = default);
    /// <summary>Enrolls the members that are not enrolled yet.</summary>
    Task EnrollAsync(long eventId, IReadOnlyCollection<ulong> userIds, DateTimeOffset now, CancellationToken ct = default);
    Task<bool> UnenrollAsync(long eventId, ulong userId, CancellationToken ct = default);
    /// <summary>Stores the final gain, place and points of each member. Points are not yet applied.</summary>
    Task SaveResultsAsync(long eventId, IReadOnlyCollection<ParticipantResult> results, CancellationToken ct = default);
    Task MarkPointsAppliedAsync(long eventId, ulong userId, DateTimeOffset now, CancellationToken ct = default);
}

/// <summary>Final data of an event: what each participant gained.</summary>
public sealed record EventFinalData(IReadOnlyList<ParticipantProgress> Progress);

/// <summary>
/// Where an event's final numbers come from. Returns null while the data is not available, which keeps the
/// event Finalizing. The Wise Old Man sync (#197) provides the real one.
/// </summary>
public interface IEventProgressSource
{
    Task<EventFinalData?> GetFinalDataAsync(ClanEvent clanEvent, IReadOnlyCollection<ulong> participantIds, CancellationToken ct = default);
}
