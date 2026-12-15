namespace RngHelpdesk.Contracts.Common.Ranks;

/// <summary>
/// Applies the stored rank thresholds to the running API without a restart: refreshes the
/// <see cref="RankResolver"/> and recomputes every rank cached in the projections.
/// </summary>
public interface IRankReloader
{
    Task ReloadAsync(CancellationToken ct = default);
}
