using RngHelpdesk.Contracts.Common.Ranks;

namespace RngHelpdesk.Infrastructure.Persistence.Points;

public sealed class InMemoryRankThresholdProvider : IRankThresholdProvider, IRankThresholdRepository
{
    private readonly List<RankThreshold> _thresholds =
    [
        new(RankRef.Point(1, "Bronze"), 0),
        new(RankRef.Point(2, "Iron"), 10),
        new(RankRef.Point(3, "Steel"), 50),
        new(RankRef.Point(4, "Mithril"), 100),
        new(RankRef.Point(5, "Adamant"), 175),
        new(RankRef.Point(6, "Rune"), 265),
        new(RankRef.Point(7, "Dragon"), 375),
        new(RankRef.Point(8, "Sapphire"), 550),
        new(RankRef.Point(9, "Emerald"), 750),
        new(RankRef.Point(10, "Ruby"), 1000),
        new(RankRef.Point(11, "Diamond"), 2000),
        new(RankRef.Point(12, "Dragonstone"), 3000),

        // Staff ranks are assigned, never earned: these are a guide for promotion only.
        new(RankRef.Staff(StaffRank.Administrator), 9000),
        new(RankRef.Staff(StaffRank.Onyx), 13000),
        new(RankRef.Staff(StaffRank.Zenyte), 14000),
        new(RankRef.Staff(StaffRank.DeputyOwner), 250000),
        new(RankRef.Staff(StaffRank.Owner), 1000000)
    ];

    public Task<IReadOnlyList<RankThreshold>> GetThresholdsAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<RankThreshold>>(_thresholds.ToList());

    public Task UpdatePointsRequiredAsync(RankRef rank, int pointsRequired, CancellationToken ct = default)
    {
        var index = _thresholds.FindIndex(t => t.Rank.IsSameRank(rank));

        if (index < 0)
            throw new InvalidOperationException($"'{rank}' has no configurable point threshold.");

        _thresholds[index] = new RankThreshold(_thresholds[index].Rank, pointsRequired);

        return Task.CompletedTask;
    }
}
