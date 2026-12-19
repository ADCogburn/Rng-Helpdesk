namespace RngHelpdesk.Contracts.Events;

/// <summary>What an event's native Discord scheduled event should look like. Once the event has started its start can no longer change.</summary>
public sealed record DiscordScheduledEventSpec(string Name, string Description, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool Started);

/// <summary>Discord could not be reached or refused the request.</summary>
public class DiscordEventException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The part of the Discord REST API (bot token, no gateway) that clan events use.</summary>
public interface IDiscordEventClient
{
    /// <summary>False until an announcement channel is set; every event step is then skipped.</summary>
    bool IsConfigured { get; }
    Task<string> CreateScheduledEventAsync(DiscordScheduledEventSpec spec, CancellationToken ct = default);
    Task EditScheduledEventAsync(string scheduledEventId, DiscordScheduledEventSpec spec, CancellationToken ct = default);
    /// <summary>Deletes a scheduled event. One that no longer exists counts as deleted.</summary>
    Task DeleteScheduledEventAsync(string scheduledEventId, CancellationToken ct = default);
    /// <summary>Posts a message to the announcement channel. Mentions render but never ping.</summary>
    Task PostAnnouncementAsync(string content, CancellationToken ct = default);
}

/// <summary>An event's Discord scheduled event and announcements, and how the last sync went.</summary>
public sealed record DiscordEventLink(
    long EventId,
    string? ScheduledEventId,
    string? SyncedHash,
    DateTimeOffset? StartPostedUtc,
    DateTimeOffset? ResultsPostedUtc,
    string? LastError,
    DateTimeOffset? LastAttemptUtc,
    DateTimeOffset? DeletedUtc);

public interface IDiscordEventLinkStore
{
    Task<DiscordEventLink?> GetAsync(long eventId, CancellationToken ct = default);
    /// <summary>Events with work left: a Discord event not deleted, or a results post not yet made.</summary>
    Task<IReadOnlyList<long>> ListUnfinishedEventIdsAsync(CancellationToken ct = default);
    Task SaveAsync(DiscordEventLink link, CancellationToken ct = default);
}
