namespace RngHelpdesk.Domain.Events;

/// <summary>What one member achieved in an event: the total gained and, for a race with a target, when it was reached.</summary>
public sealed record ParticipantProgress(ulong UserId, long Gain, DateTimeOffset? ReachedTargetUtc);

/// <summary>A member's final place and points in an event. <c>Place</c> is null when they did not qualify.</summary>
public sealed record ParticipantResult(ulong UserId, long Gain, DateTimeOffset? ReachedTargetUtc, int? Place, int Points);
