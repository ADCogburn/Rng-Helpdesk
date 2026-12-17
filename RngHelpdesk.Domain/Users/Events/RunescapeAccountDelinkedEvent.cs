using RngHelpdesk.Domain.Common;
using System.Text.Json.Serialization;

namespace RngHelpdesk.Domain.Users.Events;

public sealed class RunescapeAccountDelinkedEvent : IDomainEvent
{
    // Audting properties
    public ulong ActingUserId { get; }
    public DateTimeOffset OccurredAt { get; }

    public ulong UserId { get; }
    public string Username { get; }

    [JsonConstructor]
    public RunescapeAccountDelinkedEvent(ulong actingUserId, DateTimeOffset occurredAt, ulong userId, string username)
    {
        ActingUserId = actingUserId;
        OccurredAt = occurredAt;

        UserId = userId;
        Username = username;
    }

    public static RunescapeAccountDelinkedEvent Create(ulong actingUserId, ulong userId, string username)
    {
        return new RunescapeAccountDelinkedEvent(
            actingUserId: actingUserId,
            occurredAt: DateTimeOffset.UtcNow,
            userId: userId,
            username: username);
    }
}