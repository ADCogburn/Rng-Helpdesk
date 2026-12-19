using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Events;

public sealed class PostgresClanEventStore(AppDbContext db) : IClanEventStore
{
    private static readonly string[] Open =
        [nameof(EventStatus.Upcoming), nameof(EventStatus.Live), nameof(EventStatus.Finalizing)];

    public async Task<ClanEvent> AddAsync(ClanEvent clanEvent, CancellationToken ct = default)
    {
        var row = new ClanEventRow();
        Fill(row, clanEvent);
        db.Set<ClanEventRow>().Add(row);
        await db.SaveChangesAsync(ct);
        db.Entry(row).State = EntityState.Detached;
        return ToDomain(row);
    }

    public async Task<ClanEvent?> GetAsync(long id, CancellationToken ct = default)
    {
        var row = await db.Set<ClanEventRow>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<ClanEvent>> ListAsync(CancellationToken ct = default)
    {
        var rows = await db.Set<ClanEventRow>().AsNoTracking().OrderByDescending(x => x.StartUtc).ToListAsync(ct);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<ClanEvent>> ListOpenAsync(CancellationToken ct = default)
    {
        var rows = await db.Set<ClanEventRow>().AsNoTracking().Where(x => Open.Contains(x.Status))
            .OrderBy(x => x.StartUtc).ToListAsync(ct);
        return rows.Select(ToDomain).ToList();
    }

    public async Task SaveAsync(ClanEvent clanEvent, CancellationToken ct = default)
    {
        var row = await db.Set<ClanEventRow>().FirstOrDefaultAsync(x => x.Id == clanEvent.Id, ct)
            ?? throw new InvalidOperationException($"Event {clanEvent.Id} does not exist.");
        Fill(row, clanEvent);
        await db.SaveChangesAsync(ct);
        db.Entry(row).State = EntityState.Detached;
    }

    public async Task<IReadOnlyList<EventParticipant>> GetParticipantsAsync(long eventId, CancellationToken ct = default)
    {
        var rows = await db.Set<ClanEventParticipantRow>().AsNoTracking().Where(x => x.EventId == eventId)
            .OrderBy(x => x.EnrolledUtc).ThenBy(x => x.UserId).ToListAsync(ct);
        return rows.Select(r => new EventParticipant((ulong)r.UserId, Utc(r.EnrolledUtc), r.Gain,
            r.ReachedTargetUtc is null ? null : Utc(r.ReachedTargetUtc.Value), r.Place, r.PointsAwarded,
            r.PointsAppliedUtc is null ? null : Utc(r.PointsAppliedUtc.Value), r.HasResult)).ToList();
    }

    public async Task EnrollAsync(long eventId, IReadOnlyCollection<ulong> userIds, DateTimeOffset now, CancellationToken ct = default)
    {
        var ids = userIds.Select(u => (long)u).ToList();
        var existing = await db.Set<ClanEventParticipantRow>().Where(x => x.EventId == eventId && ids.Contains(x.UserId))
            .Select(x => x.UserId).ToListAsync(ct);

        foreach (var id in ids.Except(existing))
            db.Set<ClanEventParticipantRow>().Add(new ClanEventParticipantRow { EventId = eventId, UserId = id, EnrolledUtc = now.UtcDateTime });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent enrollment already inserted one of them.
            db.ChangeTracker.Clear();
        }
    }

    public async Task<bool> UnenrollAsync(long eventId, ulong userId, CancellationToken ct = default)
    {
        var id = (long)userId;
        var removed = await db.Set<ClanEventParticipantRow>().Where(x => x.EventId == eventId && x.UserId == id)
            .ExecuteDeleteAsync(ct);
        return removed > 0;
    }

    public async Task SaveResultsAsync(long eventId, IReadOnlyCollection<ParticipantResult> results, CancellationToken ct = default)
    {
        foreach (var r in results)
        {
            var id = (long)r.UserId;
            var reached = r.ReachedTargetUtc?.UtcDateTime;
            await db.Set<ClanEventParticipantRow>().Where(x => x.EventId == eventId && x.UserId == id && !x.HasResult)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.HasResult, true)
                    .SetProperty(x => x.Gain, r.Gain)
                    .SetProperty(x => x.ReachedTargetUtc, reached)
                    .SetProperty(x => x.Place, r.Place)
                    .SetProperty(x => x.PointsAwarded, r.Points), ct);
        }
    }

    public async Task MarkPointsAppliedAsync(long eventId, ulong userId, DateTimeOffset now, CancellationToken ct = default)
    {
        var id = (long)userId;
        var utc = now.UtcDateTime;
        await db.Set<ClanEventParticipantRow>().Where(x => x.EventId == eventId && x.UserId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PointsAppliedUtc, utc), ct);
    }

    private static void Fill(ClanEventRow row, ClanEvent e)
    {
        row.Name = e.Name;
        row.Description = e.Description;
        row.Category = e.Category.ToString();
        row.StartUtc = e.StartUtc.UtcDateTime;
        row.EndUtc = e.EndUtc.UtcDateTime;
        row.Metrics = string.Join('\n', e.Metrics);
        row.TargetAmount = e.TargetAmount;
        row.AutoEnroll = e.AutoEnroll;
        row.MinimumGain = e.MinimumGain;
        row.ParticipationPoints = e.Points.Participation;
        row.ThirdPoints = e.Points.Third;
        row.SecondPoints = e.Points.Second;
        row.FirstPoints = e.Points.First;
        row.Status = e.Status.ToString();
        row.CreatedBy = (long)e.CreatedBy;
        row.CreatedUtc = e.CreatedUtc.UtcDateTime;
    }

    private static ClanEvent ToDomain(ClanEventRow r) => ClanEvent.Restore(
        r.Id, r.Name, r.Description, Enum.Parse<EventCategory>(r.Category), Utc(r.StartUtc), Utc(r.EndUtc),
        r.Metrics.Split('\n', StringSplitOptions.RemoveEmptyEntries), r.TargetAmount, r.AutoEnroll, r.MinimumGain,
        new EventPoints(r.ParticipationPoints, r.ThirdPoints, r.SecondPoints, r.FirstPoints),
        Enum.Parse<EventStatus>(r.Status), (ulong)r.CreatedBy, Utc(r.CreatedUtc));

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
