namespace RngHelpdesk.Contracts.Events;

/// <summary>What an event's native Discord scheduled event should look like. Once the event has started its start can no longer change.</summary>
public sealed record DiscordScheduledEventSpec(string Name, string Description, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool Started, string Location);

/// <summary>Discord could not be reached or refused the request.</summary>
public class DiscordEventException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The part of the Discord REST API (bot token, no gateway) that clan events use.</summary>
public interface IDiscordEventClient
{
    /// <summary>False until the bot and the server are set; every event step is then skipped.</summary>
    bool IsConfigured { get; }
    Task<string> CreateScheduledEventAsync(DiscordScheduledEventSpec spec, CancellationToken ct = default);
    Task EditScheduledEventAsync(string scheduledEventId, DiscordScheduledEventSpec spec, CancellationToken ct = default);
    /// <summary>Deletes a scheduled event. One that no longer exists counts as deleted.</summary>
    Task DeleteScheduledEventAsync(string scheduledEventId, CancellationToken ct = default);
}

/// <summary>An event's Discord scheduled event, and how the last sync went.</summary>
public sealed record DiscordEventLink(
    long EventId,
    string? ScheduledEventId,
    string? SyncedHash,
    string? LastError,
    DateTimeOffset? LastAttemptUtc,
    DateTimeOffset? DoneUtc);

public interface IDiscordEventLinkStore
{
    Task<DiscordEventLink?> GetAsync(long eventId, CancellationToken ct = default);
    /// <summary>Events whose Discord event is not done (deleted after a cancel, or left alone once the event completed).</summary>
    Task<IReadOnlyList<long>> ListUnfinishedEventIdsAsync(CancellationToken ct = default);
    Task SaveAsync(DiscordEventLink link, CancellationToken ct = default);
}
