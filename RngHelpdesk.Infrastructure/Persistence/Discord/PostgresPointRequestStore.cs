using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.PointRequests;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Discord;

public sealed class PostgresPointRequestStore(AppDbContext db) : IPointRequestStore
{
    private static readonly string Pending = nameof(PointRequestStatus.Pending);

    public Task<int> CountPendingAsync(ulong discordId, CancellationToken ct = default)
    {
        var id = (long)discordId;
        return db.Set<PointRequestRow>().CountAsync(x => x.DiscordId == id && x.Status == Pending, ct);
    }

    public async Task<PointRequest> AddPendingAsync(NewPointRequest request, CancellationToken ct = default)
    {
        var row = new PointRequestRow
        {
            DiscordId = (long)request.DiscordId,
            DiscordUsername = request.DiscordUsername,
            Description = request.Description,
            Status = Pending,
            CreatedUtc = DateTime.UtcNow
        };
        db.Set<PointRequestRow>().Add(row);
        await db.SaveChangesAsync(ct);
        return ToRequest(row);
    }

    public async Task<PointRequest?> GetAsync(long id, CancellationToken ct = default)
    {
        var row = await db.Set<PointRequestRow>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? null : ToRequest(row);
    }

    public Task AttachReviewAsync(long id, string messageId, string? imageUrl, CancellationToken ct = default) =>
        db.Set<PointRequestRow>().Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReviewMessageId, messageId).SetProperty(x => x.ImageUrl, imageUrl), ct);

    public async Task<bool> TryDecideAsync(
        long id, PointRequestStatus status, int? points, string? declineReason, ulong decidedBy, CancellationToken ct = default)
    {
        var by = (long)decidedBy;
        var now = DateTime.UtcNow;
        var changed = await db.Set<PointRequestRow>()
            .Where(x => x.Id == id && x.Status == Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, status.ToString())
                .SetProperty(x => x.Points, points)
                .SetProperty(x => x.DeclineReason, declineReason)
                .SetProperty(x => x.DecidedUtc, now)
                .SetProperty(x => x.DecidedBy, by), ct);
        return changed == 1;
    }

    public Task ReopenAsync(long id, CancellationToken ct = default) =>
        db.Set<PointRequestRow>().Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, Pending)
                .SetProperty(x => x.Points, (int?)null)
                .SetProperty(x => x.DeclineReason, (string?)null)
                .SetProperty(x => x.DecidedUtc, (DateTime?)null)
                .SetProperty(x => x.DecidedBy, (long?)null), ct);

    public Task DeletePendingAsync(long id, CancellationToken ct = default) =>
        db.Set<PointRequestRow>().Where(x => x.Id == id && x.Status == Pending).ExecuteDeleteAsync(ct);

    private static PointRequest ToRequest(PointRequestRow x) => new(
        x.Id, (ulong)x.DiscordId, x.DiscordUsername, x.Description, Enum.Parse<PointRequestStatus>(x.Status), x.Points);
}
