using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Points;

public sealed class PostgresRankThresholdRepository : IRankThresholdRepository
{
    private readonly AppDbContext _db;

    public PostgresRankThresholdRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task UpdatePointsRequiredAsync(RankRef rank, int pointsRequired, CancellationToken ct = default)
    {
        var row = rank.IsStaff
            ? await _db.Set<RankThresholdRow>().SingleAsync(x => x.IsStaff && x.Name == rank.Name, ct)
            : await _db.Set<RankThresholdRow>().SingleAsync(x => !x.IsStaff && x.Id == rank.Id, ct);

        row.PointsRequired = pointsRequired;

        await _db.SaveChangesAsync(ct);
    }

    public async Task<RankRef> AddPointRankAsync(string name, int pointsRequired, CancellationToken ct = default)
    {
        var row = new RankThresholdRow { Name = name, PointsRequired = pointsRequired, IsStaff = false };

        _db.Set<RankThresholdRow>().Add(row);
        await _db.SaveChangesAsync(ct);

        return RankRef.Point(row.Id, row.Name);
    }

    public async Task RenamePointRankAsync(int id, string name, CancellationToken ct = default)
    {
        var row = await _db.Set<RankThresholdRow>().SingleAsync(x => !x.IsStaff && x.Id == id, ct);

        row.Name = name;

        await _db.SaveChangesAsync(ct);
    }

    public async Task SetPointRankIconAsync(int id, string? iconName, CancellationToken ct = default)
    {
        var row = await _db.Set<RankThresholdRow>().SingleAsync(x => !x.IsStaff && x.Id == id, ct);

        row.IconName = iconName;

        await _db.SaveChangesAsync(ct);
    }

    public async Task DeletePointRankAsync(int id, CancellationToken ct = default)
    {
        var row = await _db.Set<RankThresholdRow>().SingleAsync(x => !x.IsStaff && x.Id == id, ct);

        _db.Set<RankThresholdRow>().Remove(row);

        await _db.SaveChangesAsync(ct);
    }
}
