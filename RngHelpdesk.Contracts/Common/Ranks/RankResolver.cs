using RngHelpdesk.Contracts.Security;

namespace RngHelpdesk.Contracts.Common.Ranks;

public sealed class RankResolver
{
    private volatile IReadOnlyList<RankThreshold> _thresholds;

    public RankResolver(IReadOnlyList<RankThreshold> thresholds)
    {
        _thresholds = Order(thresholds);
    }

    /// <summary>Swaps in a new set of thresholds. Resolutions already in flight finish on the old set.</summary>
    public void Update(IReadOnlyList<RankThreshold> thresholds) => _thresholds = Order(thresholds);

    // Staff ranks carry a threshold too, but only as a guide for promotion: points never earn them.
    private static IReadOnlyList<RankThreshold> Order(IReadOnlyList<RankThreshold> thresholds) =>
        thresholds
            .Where(t => !t.IsStaff)
            .OrderByDescending(t => t.PointsRequired)
            .ToList();

    /// <summary>
    /// A User's rank is determined by their points, unless they are an admin of some sort (which then overrides the rank regardless of points).
    /// </summary>
    /// <param name="user"></param>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    public RankRef Resolve(
       AppRole appRole,
       int totalClanPoints)
    {
        if (appRole != AppRole.Member)
        {
            return RankHelper.FromAppRole(appRole);
        }

        var thresholds = _thresholds;

        var match = thresholds.FirstOrDefault(t => totalClanPoints >= t.PointsRequired);

        if (match is null)
            throw new InvalidOperationException("No rank threshold matched.");

        return match.Rank;
    }
}