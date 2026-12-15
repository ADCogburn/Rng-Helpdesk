namespace RngHelpdesk.Contracts.Dink;

public sealed record DinkChannel(int Id, string Name, string WebhookUrl, bool IsPrimary);

/// <summary>A type's route. A null <see cref="ChannelId"/> means the type is dropped.</summary>
public sealed record DinkTypeRoute(string Type, int? ChannelId);

public sealed record DinkRouting(IReadOnlyList<DinkChannel> Channels, IReadOnlyList<DinkTypeRoute> Types);

/// <summary>The routing table: named channels (one is Primary, the catch-all) and per-type routes.</summary>
public interface IDinkRoutingStore
{
    Task<DinkRouting> GetAsync(CancellationToken ct = default);

    Task<int> AddChannelAsync(string name, string webhookUrl, CancellationToken ct = default);

    /// <summary>False when no channel has that id.</summary>
    Task<bool> UpdateChannelAsync(int id, string name, string webhookUrl, CancellationToken ct = default);

    /// <summary>Routes the type to the channel, or drops it when <paramref name="channelId"/> is null.</summary>
    Task SetTypeRouteAsync(string type, int? channelId, CancellationToken ct = default);

    /// <summary>Removes the type's entry so it falls back to Primary.</summary>
    Task RemoveTypeRouteAsync(string type, CancellationToken ct = default);
}

public sealed record GetDinkRoutingQuery(ulong ActingUserId = 0);

public sealed record GetDinkRoutingResponse(IReadOnlyList<DinkChannel> Channels, IReadOnlyList<DinkTypeRoute> Types);

/// <summary>Adds a channel when <paramref name="Id"/> is null, otherwise edits that channel.</summary>
public sealed record SaveDinkChannelCommand(int? Id, string Name, string WebhookUrl, ulong ActingUserId = 0);

public sealed record SetDinkTypeRouteCommand(string Type, int? ChannelId, ulong ActingUserId = 0);

public sealed record RemoveDinkTypeRouteCommand(string Type, ulong ActingUserId = 0);

public sealed record RotateDinkTokenCommand(ulong ActingUserId = 0);

/// <summary>The new token, shown once. Only its hash is stored.</summary>
public sealed record RotateDinkTokenResponse(string Token);
