using RngHelpdesk.Contracts.Common.Ranks;

namespace RngHelpdesk.Infrastructure.Persistence.Points;

public sealed class InMemoryRankThresholdProvider : IRankThresholdProvider, IRankThresholdRepository
{
    private readonly List<RankThreshold> _thresholds =
    [
        new(Rank.Bronze, 0),
        new(Rank.Iron, 10),
        new(Rank.Steel, 50),
        new(Rank.Mithril, 100),
        new(Rank.Adamant, 175),
        new(Rank.Rune, 265),
        new(Rank.Dragon, 375),
        new(Rank.Sapphire, 550),
        new(Rank.Emerald, 750),
        new(Rank.Ruby, 1000),
        new(Rank.Diamond, 2000),
        new(Rank.Dragonstone, 3000),

        // Staff ranks are assigned, never earned: these are a guide for promotion only.
        new(Rank.Administrator, 9000),
        new(Rank.Onyx, 13000),
        new(Rank.Zenyte, 14000),
        new(Rank.DeputyOwner, 250000),
        new(Rank.Owner, 1000000)
    ];

    public Task<IReadOnlyList<RankThreshold>> GetThresholdsAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<RankThreshold>>(_thresholds.ToList());

    public Task UpdatePointsRequiredAsync(Rank rank, int pointsRequired, CancellationToken ct = default)
    {
        var index = _thresholds.FindIndex(t => t.Rank == rank);

        if (index < 0)
            throw new InvalidOperationException($"'{rank}' has no configurable point threshold.");

        _thresholds[index] = new RankThreshold(rank, pointsRequired);

        return Task.CompletedTask;
    }
}
