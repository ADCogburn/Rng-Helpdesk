using RngHelpdesk.Domain.Events;

namespace RngHelpdesk.Contracts.Events;

public sealed record EventPointsBody(int Participation, int Third, int Second, int First);

/// <summary>Create or fully replace an event. Null minimum gain or points mean the defaults.</summary>
public sealed record SaveEventCommand(
    ulong ActingUserId,
    long? EventId,
    string Name,
    string? Description,
    EventCategory Category,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    IReadOnlyList<string> Metrics,
    long? TargetAmount,
    bool AutoEnroll = true,
    long? MinimumGain = null,
    EventPointsBody? Points = null);

public sealed record CancelEventCommand(ulong ActingUserId, long EventId);

public sealed record EnrollInEventCommand(ulong UserId, long EventId);

public sealed record LeaveEventCommand(ulong UserId, long EventId);

public sealed record GetEventsQuery(ulong ViewerId);

public sealed record GetEventQuery(ulong ViewerId, long EventId);

public sealed record EventView(
    long Id,
    string Name,
    string Description,
    EventCategory Category,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    IReadOnlyList<string> Metrics,
    long? TargetAmount,
    bool AutoEnroll,
    long MinimumGain,
    EventPointsBody Points,
    EventStatus Status,
    int ParticipantCount,
    bool Enrolled,
    /// <summary>Why the last push to Wise Old Man failed, while it keeps failing; otherwise null.</summary>
    string? WomWarning = null);

public sealed record EventParticipantView(
    ulong UserId,
    string? Rsn,
    long? Gain,
    int? Place,
    int PointsAwarded);

public sealed record EventDetailView(EventView Event, IReadOnlyList<EventParticipantView> Participants);

public sealed record GetEventsResponse(IReadOnlyList<EventView> Events);
