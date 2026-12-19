using RngHelpdesk.Contracts.Events;

namespace RngHelpdesk.Infrastructure.Persistence.Events;

/// <summary>In-memory link store, for tests.</summary>
public sealed class InMemoryWomCompetitionStore : IWomCompetitionStore
{
    private readonly Dictionary<(long, string), WomLink> _links = [];

    public Task<IReadOnlyList<WomLink>> ListAsync(long eventId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<WomLink>>(_links.Values.Where(l => l.EventId == eventId).OrderBy(l => l.Metric).ToList());

    public Task<IReadOnlyList<long>> ListEventIdsWithActiveLinksAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<long>>(_links.Values.Where(l => l.DeletedUtc is null).Select(l => l.EventId).Distinct().ToList());

    public Task SaveAsync(WomLink link, CancellationToken ct = default)
    {
        _links[(link.EventId, link.Metric)] = link;
        return Task.CompletedTask;
    }
}
