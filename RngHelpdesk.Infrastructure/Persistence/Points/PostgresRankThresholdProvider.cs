using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Points;

public sealed class PostgresRankThresholdProvider : IRankThresholdProvider
{
    private readonly AppDbContext _db;

    public PostgresRankThresholdProvider(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Point ranks first in ascending points, then staff guides in ascending points.</summary>
    public async Task<IReadOnlyList<RankThreshold>> GetThresholdsAsync(CancellationToken ct = default)
    {
        var rows = await _db.Set<RankThresholdRow>()
            .OrderBy(x => x.IsStaff)
            .ThenBy(x => x.PointsRequired)
            .ToListAsync(ct);

        return rows
            .Select(x => new RankThreshold(
                x.IsStaff ? new RankRef(null, x.Name) : RankRef.Point(x.Id, x.Name, x.IconName),
                x.PointsRequired))
            .ToList();
    }
}
