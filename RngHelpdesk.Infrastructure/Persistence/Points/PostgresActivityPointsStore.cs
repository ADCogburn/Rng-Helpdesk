using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Points;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Points;

public sealed class PostgresActivityPointsStore(AppDbContext db) : IActivityPointsStore
{
    private static DateTimeOffset Utc(DateTime d) => new(DateTime.SpecifyKind(d, DateTimeKind.Utc));

    public async Task<ActivityPointsSettings> GetSettingsAsync(CancellationToken ct = default)
    {
        var row = await db.Set<ActivitySettingsRow>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1, ct);
        return row is null
            ? ActivityPointsSettings.Default
            : new ActivityPointsSettings(row.MinimumXp, row.Points, row.UpdatedBy is { } by ? (ulong)by : null, row.UpdatedUtc is { } at ? Utc(at) : null);
    }

    public async Task SaveSettingsAsync(int minimumXp, int points, ulong actingUserId, CancellationToken ct = default)
    {
        var row = await db.Set<ActivitySettingsRow>().FirstOrDefaultAsync(x => x.Id == 1, ct);
        if (row is null)
        {
            row = new ActivitySettingsRow { Id = 1 };
            db.Set<ActivitySettingsRow>().Add(row);
        }

        row.MinimumXp = minimumXp;
        row.Points = points;
        row.UpdatedBy = (long)actingUserId;
        row.UpdatedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> IsMonthDoneAsync(DateOnly monthStart, CancellationToken ct = default) =>
        db.Set<ActivityRunRow>().AsNoTracking().AnyAsync(x => x.Month == monthStart, ct);

    public async Task MarkMonthDoneAsync(DateOnly monthStart, DateTimeOffset at, CancellationToken ct = default)
    {
        if (await db.Set<ActivityRunRow>().AnyAsync(x => x.Month == monthStart, ct))
            return;

        db.Set<ActivityRunRow>().Add(new ActivityRunRow { Month = monthStart, CompletedUtc = at.UtcDateTime });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlySet<ulong>> GetClaimedAsync(DateOnly monthStart, CancellationToken ct = default) =>
        (await db.Set<ActivityAwardRow>().AsNoTracking().Where(x => x.Month == monthStart).Select(x => x.UserId).ToListAsync(ct))
        .Select(x => (ulong)x).ToHashSet();

    public async Task<bool> TryClaimAsync(DateOnly monthStart, ulong userId, int points, DateTimeOffset at, CancellationToken ct = default)
    {
        // The primary key (month, member) makes the insert the claim: a second one inserts nothing.
        var rows = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""INSERT INTO points.activity_awards ("Month", "UserId", "Points", "AwardedUtc") VALUES ({monthStart}, {(long)userId}, {points}, {at.UtcDateTime}) ON CONFLICT DO NOTHING""",
            ct);
        return rows == 1;
    }

    public async Task ReleaseClaimAsync(DateOnly monthStart, ulong userId, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""DELETE FROM points.activity_awards WHERE "Month" = {monthStart} AND "UserId" = {(long)userId}""", ct);
}
