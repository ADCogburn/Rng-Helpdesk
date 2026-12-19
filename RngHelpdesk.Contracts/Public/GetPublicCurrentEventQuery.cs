using RngHelpdesk.Domain.Events;

namespace RngHelpdesk.Contracts.Public;

public sealed class GetPublicCurrentEventQuery;

/// <summary>The live event ending soonest and its top three. Event is null while nothing is live.</summary>
public sealed class GetPublicCurrentEventResponse
{
    public PublicCurrentEvent? Event { get; init; }
}

/// <param name="Standings">Up to three leaders by current gain; empty while Wise Old Man has no numbers. RSN and numbers only.</param>
public sealed record PublicCurrentEvent(
    long Id,
    string Name,
    EventCategory Category,
    IReadOnlyList<string> Metrics,
    long? TargetAmount,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    IReadOnlyList<PublicEventStanding> Standings);

public sealed record PublicEventStanding(int Place, string Rsn, long Gain);
