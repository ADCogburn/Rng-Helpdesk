namespace RngHelpdesk.Contracts.Events;

/// <summary>What a Wise Old Man competition should look like. With several metrics it ranks by their combined gain.</summary>
public sealed record WomCompetitionSpec(
    string Title, IReadOnlyList<string> Metrics, DateTimeOffset StartsAt, DateTimeOffset EndsAt, IReadOnlyList<string> Participants);

/// <summary>A created competition. The verification code is needed for every later change.</summary>
public sealed record WomCompetition(long Id, string VerificationCode);

/// <summary>One player's progress in a competition: the combined gain and, when known, the gain in each metric.</summary>
public sealed record WomParticipation(string Username, long Gained, IReadOnlyDictionary<string, long>? GainedByMetric = null);

/// <summary>A player's metric value at a moment.</summary>
public sealed record WomValuePoint(DateTimeOffset At, long Value);

/// <summary>A member of the clan's Wise Old Man group and the role it holds there (WOM's lowercase snake_case id, e.g. <c>deputy_owner</c>).</summary>
public sealed record WomGroupMember(string Username, string Role);

/// <summary>Wise Old Man could not be reached or refused the request.</summary>
public class WomException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The part of the Wise Old Man API (v2) that clan events use.</summary>
public interface IWomClient
{
    /// <summary>
    /// True when competitions belong to the clan's Wise Old Man group. They then cover every group member,
    /// so no participant list is sent; the event's own participants are picked out when reading final data.
    /// </summary>
    bool LinksToGroup { get; }
    Task<WomCompetition> CreateAsync(WomCompetitionSpec spec, CancellationToken ct = default);
    Task EditAsync(long id, string verificationCode, WomCompetitionSpec spec, CancellationToken ct = default);
    /// <summary>Deletes a competition. One that no longer exists counts as deleted.</summary>
    Task DeleteAsync(long id, string verificationCode, CancellationToken ct = default);
    /// <summary>Asks Wise Old Man to refresh every outdated participant.</summary>
    Task UpdateAllAsync(long id, string verificationCode, CancellationToken ct = default);
    /// <summary>
    /// Every participant's gain in the given metrics over the competition's window, whatever metrics the
    /// competition itself currently holds.
    /// </summary>
    Task<IReadOnlyList<WomParticipation>> GetParticipationsAsync(long id, IReadOnlyList<string> metrics, CancellationToken ct = default);
    /// <summary>Every member of the configured group with their role. Needs <see cref="LinksToGroup"/>.</summary>
    Task<IReadOnlyList<WomGroupMember>> GetGroupMembersAsync(CancellationToken ct = default);
    /// <summary>Overall experience a player gained between two moments; zero for a player Wise Old Man doesn't track.</summary>
    Task<long> GetOverallGainedAsync(string username, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
    /// <summary>Snapshots of one player's metric between two moments, oldest first.</summary>
    Task<IReadOnlyList<WomValuePoint>> GetTimelineAsync(string username, string metric, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}

/// <summary>
/// An event's competition on Wise Old Man, and how its last sync went. <paramref name="Metric"/> is the metric the
/// link was first created with and only identifies the row; the competition holds all of the event's metrics.
/// </summary>
public sealed record WomLink(
    long EventId,
    string Metric,
    long? WomId,
    string? VerificationCode,
    string? SyncedHash,
    string? LastError,
    DateTimeOffset? LastAttemptUtc,
    DateTimeOffset? DeletedUtc)
{
    /// <summary>The link of the event's competition: the first one that exists on Wise Old Man.</summary>
    public static WomLink? Primary(IEnumerable<WomLink> links) =>
        links.FirstOrDefault(l => l.DeletedUtc is null && l.WomId is not null);
}

public interface IWomCompetitionStore
{
    Task<IReadOnlyList<WomLink>> ListAsync(long eventId, CancellationToken ct = default);
    /// <summary>Events that still have a competition on Wise Old Man (not deleted).</summary>
    Task<IReadOnlyList<long>> ListEventIdsWithActiveLinksAsync(CancellationToken ct = default);
    /// <summary>Inserts or replaces the link with the same event and <see cref="WomLink.Metric"/>.</summary>
    Task SaveAsync(WomLink link, CancellationToken ct = default);
}
