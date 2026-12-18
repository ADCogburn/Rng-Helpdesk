using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Applications;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Discord;

public sealed class PostgresApplicationStore(AppDbContext db) : IApplicationStore
{
    private static readonly string Pending = nameof(ApplicationStatus.Pending);

    public Task<bool> HasPendingAsync(ulong discordId, CancellationToken ct = default)
    {
        var id = (long)discordId;
        return db.Set<ApplicationRow>().AnyAsync(x => x.DiscordId == id && x.Status == Pending, ct);
    }

    public async Task<ClanApplication?> AddPendingAsync(NewApplication application, CancellationToken ct = default)
    {
        var row = new ApplicationRow
        {
            DiscordId = (long)application.DiscordId,
            DiscordUsername = application.DiscordUsername,
            Rsns = string.Join('\n', application.Rsns),
            FavoriteBoss = application.FavoriteBoss,
            Interests = string.Join(',', application.Interests),
            HowFound = application.HowFound,
            Status = Pending,
            CreatedUtc = DateTime.UtcNow
        };
        db.Set<ApplicationRow>().Add(row);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // The unique index on pending applications rejected a duplicate.
            db.Entry(row).State = EntityState.Detached;
            return null;
        }

        return ToApplication(row);
    }

    public async Task<ClanApplication?> GetAsync(long id, CancellationToken ct = default)
    {
        var row = await db.Set<ApplicationRow>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? null : ToApplication(row);
    }

    public async Task<bool> TryDecideAsync(long id, ApplicationStatus status, ulong decidedBy, CancellationToken ct = default)
    {
        var by = (long)decidedBy;
        var now = DateTime.UtcNow;
        var changed = await db.Set<ApplicationRow>()
            .Where(x => x.Id == id && x.Status == Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, status.ToString())
                .SetProperty(x => x.DecidedUtc, now)
                .SetProperty(x => x.DecidedBy, by), ct);
        return changed == 1;
    }

    public Task DeletePendingAsync(long id, CancellationToken ct = default) =>
        db.Set<ApplicationRow>().Where(x => x.Id == id && x.Status == Pending).ExecuteDeleteAsync(ct);

    private static ClanApplication ToApplication(ApplicationRow x) => new(
        x.Id, (ulong)x.DiscordId, x.DiscordUsername,
        x.Rsns.Split('\n', StringSplitOptions.RemoveEmptyEntries),
        x.FavoriteBoss,
        x.Interests.Split(',', StringSplitOptions.RemoveEmptyEntries),
        x.HowFound,
        Enum.Parse<ApplicationStatus>(x.Status));
}
