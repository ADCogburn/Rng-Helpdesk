using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Infrastructure.Common;

namespace RngHelpdesk.Infrastructure.Persistence.Points;

public sealed class RankReloader(
    IRankThresholdProvider provider,
    RankResolver rankResolver,
    IEnumerable<IRankDependentProjection> projections) : IRankReloader
{
    // Reloads can run concurrently (each admin request has its own scope), so serialise them:
    // otherwise an older snapshot could be applied after a newer one.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task ReloadAsync(CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);

        try
        {
            rankResolver.Update(await provider.GetThresholdsAsync(ct));

            foreach (var projection in projections)
                projection.RecomputeRanks();
        }
        finally
        {
            Gate.Release();
        }
    }
}
