using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Infrastructure.Persistence.Contexts;
using RngHelpdesk.Infrastructure.Persistence.Points;

namespace RngHelpdesk.Infrastructure.Tests;

public sealed class PostgresRankThresholdRepositoryTests : IClassFixture<MigrationFixture>
{
    private readonly MigrationFixture _fixture;

    public PostgresRankThresholdRepositoryTests(MigrationFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task UpdatePointsRequiredAsync_ExistingRank_PersistsTheNewValue()
    {
        await using var db = _fixture.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync();

        await new PostgresRankThresholdRepository(db).UpdatePointsRequiredAsync(RankRef.Point(2, "Iron"), 12_345);

        var row = await db.Set<RankThresholdRow>().SingleAsync(x => x.Id == 2);
        Assert.Equal(12_345, row.PointsRequired);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task UpdatePointsRequiredAsync_RankNotInTable_Throws()
    {
        await using var db = _fixture.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync();

        await db.Set<RankThresholdRow>().Where(x => x.Name == "Administrator").ExecuteDeleteAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new PostgresRankThresholdRepository(db).UpdatePointsRequiredAsync(RankRef.Staff(StaffRank.Administrator), 100));

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task AddRenameDelete_PointRank_PersistsEachStep()
    {
        await using var db = _fixture.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync();
        var repository = new PostgresRankThresholdRepository(db);

        var added = await repository.AddPointRankAsync("Cobalt", 110);
        Assert.NotNull(added.Id);
        Assert.Equal(110, (await db.Set<RankThresholdRow>().SingleAsync(x => x.Id == added.Id)).PointsRequired);

        await repository.RenamePointRankAsync(added.Id!.Value, "Cobalt II");
        Assert.Equal("Cobalt II", (await db.Set<RankThresholdRow>().SingleAsync(x => x.Id == added.Id)).Name);

        await repository.DeletePointRankAsync(added.Id!.Value);
        Assert.False(await db.Set<RankThresholdRow>().AnyAsync(x => x.Id == added.Id));

        await tx.RollbackAsync();
    }
}
