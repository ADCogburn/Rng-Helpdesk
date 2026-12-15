using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Infrastructure.Persistence.Contexts;
using RngHelpdesk.Infrastructure.Persistence.Points;

namespace RngHelpdesk.Infrastructure.Tests;

public sealed class PostgresRankThresholdProviderTests : IClassFixture<MigrationFixture>
{
    private readonly MigrationFixture _fixture;

    public PostgresRankThresholdProviderTests(MigrationFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GetThresholdsAsync_MapsEverySeededRow_IdNameAndPointsRequiredMatchTheTable()
    {
        await using var db = _fixture.CreateContext();

        var rawRows = await db.Set<RankThresholdRow>()
            .OrderBy(x => x.IsStaff)
            .ThenBy(x => x.PointsRequired)
            .ToListAsync();

        var thresholds = await new PostgresRankThresholdProvider(db).GetThresholdsAsync();

        Assert.Equal(
            rawRows.Select(r => (Id: r.IsStaff ? (int?)null : r.Id, r.Name, r.PointsRequired)),
            thresholds.Select(t => (t.Rank.Id, t.Rank.Name, t.PointsRequired)));
    }

    [Fact]
    public async Task GetThresholdsAsync_ListsPointRanksBeforeStaffRanks_EachAscendingByPoints()
    {
        await using var db = _fixture.CreateContext();

        var thresholds = await new PostgresRankThresholdProvider(db).GetThresholdsAsync();

        var firstStaff = thresholds.ToList().FindIndex(t => t.IsStaff);

        Assert.Equal("Bronze", thresholds[0].Rank.Name);
        Assert.All(thresholds.Skip(firstStaff), t => Assert.True(t.IsStaff));
        Assert.Equal(thresholds.Take(firstStaff).OrderBy(t => t.PointsRequired), thresholds.Take(firstStaff));
    }

    [Fact]
    public async Task GetThresholdsAsync_ReflectsRowsEditedInTheTable_ProvingThresholdsAreLiveNotHardcoded()
    {
        await using var db = _fixture.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync();

        var ironRow = await db.Set<RankThresholdRow>().SingleAsync(x => x.Name == "Iron");
        ironRow.PointsRequired = 12_345;
        ironRow.Name = "Tin";
        await db.SaveChangesAsync();

        var thresholds = await new PostgresRankThresholdProvider(db).GetThresholdsAsync();

        var tin = thresholds.Single(t => t.Rank.Id == ironRow.Id);
        Assert.Equal("Tin", tin.Rank.Name);
        Assert.Equal(12_345, tin.PointsRequired);

        await tx.RollbackAsync();
    }
}
