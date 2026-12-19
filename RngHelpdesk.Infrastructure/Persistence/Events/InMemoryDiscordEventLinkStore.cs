using RngHelpdesk.Contracts.Events;

namespace RngHelpdesk.Infrastructure.Persistence.Events;

/// <summary>In-memory link store, for tests.</summary>
public sealed class InMemoryDiscordEventLinkStore : IDiscordEventLinkStore
{
    private readonly Dictionary<long, DiscordEventLink> _links = [];

    public Task<DiscordEventLink?> GetAsync(long eventId, CancellationToken ct = default) =>
        Task.FromResult(_links.GetValueOrDefault(eventId));

    public Task<IReadOnlyList<long>> ListUnfinishedEventIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<long>>(_links.Values.Where(IsUnfinished).Select(l => l.EventId).ToList());

    public Task SaveAsync(DiscordEventLink link, CancellationToken ct = default)
    {
        _links[link.EventId] = link;
        return Task.CompletedTask;
    }

    internal static bool IsUnfinished(DiscordEventLink l) => l.DeletedUtc is null && l.ResultsPostedUtc is null;
}
