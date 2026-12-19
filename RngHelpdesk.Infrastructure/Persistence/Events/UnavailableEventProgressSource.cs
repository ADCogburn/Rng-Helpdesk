using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;

namespace RngHelpdesk.Infrastructure.Persistence.Events;

/// <summary>
/// Placeholder until the Wise Old Man sync (#197) lands: no final data is ever available,
/// so events stay Finalizing.
/// </summary>
public sealed class UnavailableEventProgressSource : IEventProgressSource
{
    public Task<EventFinalData?> GetFinalDataAsync(ClanEvent clanEvent, IReadOnlyCollection<ulong> participantIds, CancellationToken ct = default) =>
        Task.FromResult<EventFinalData?>(null);
}
