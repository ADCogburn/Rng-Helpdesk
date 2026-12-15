namespace RngHelpdesk.Infrastructure.Common;

/// <summary>A projection that caches ranks and must recompute them when the rank thresholds change.</summary>
public interface IRankDependentProjection
{
    void RecomputeRanks();
}
