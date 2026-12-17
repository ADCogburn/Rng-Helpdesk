namespace RngHelpdesk.Contracts.Common.Ranks;

/// <summary>
/// Write side for rank thresholds, kept separate from the read-only <see cref="IRankThresholdProvider"/>
/// (mirroring the projection/repository read-write split used elsewhere in this codebase).
/// </summary>
public interface IRankThresholdRepository
{
    Task UpdatePointsRequiredAsync(RankRef rank, int pointsRequired, CancellationToken ct = default);

    /// <summary>Adds a point rank and returns it with its generated id.</summary>
    Task<RankRef> AddPointRankAsync(string name, int pointsRequired, CancellationToken ct = default);

    Task RenamePointRankAsync(int id, string name, CancellationToken ct = default);

    /// <summary>Sets a point rank's preset icon name, or clears it (null) back to the default gem.</summary>
    Task SetPointRankIconAsync(int id, string? iconName, CancellationToken ct = default);

    Task DeletePointRankAsync(int id, CancellationToken ct = default);
}
