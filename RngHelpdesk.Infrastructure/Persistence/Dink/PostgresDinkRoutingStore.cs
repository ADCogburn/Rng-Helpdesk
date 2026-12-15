using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresDinkRoutingStore(AppDbContext db) : IDinkRoutingStore
{
    public async Task<DinkRouting> GetAsync(CancellationToken ct = default)
    {
        var primary = await db.Set<DinkPrimaryWebhookRow>().AsNoTracking()
            .Select(x => x.WebhookUrl).SingleOrDefaultAsync(ct);

        var types = await db.Set<DinkTypeWebhookRow>().AsNoTracking()
            .ToDictionaryAsync(x => x.Type, x => new DinkTypeRoute(x.WebhookUrl, x.Drop), ct);

        return new DinkRouting(primary ?? "", types);
    }

    public async Task SetPrimaryAsync(string webhookUrl, CancellationToken ct = default)
    {
        var row = await db.Set<DinkPrimaryWebhookRow>().SingleOrDefaultAsync(ct);

        if (row is null)
            db.Set<DinkPrimaryWebhookRow>().Add(new DinkPrimaryWebhookRow { WebhookUrl = webhookUrl });
        else
            row.WebhookUrl = webhookUrl;

        await db.SaveChangesAsync(ct);
    }

    public async Task SetTypeAsync(string type, string webhookUrl, bool drop, CancellationToken ct = default)
    {
        var row = await db.Set<DinkTypeWebhookRow>().SingleOrDefaultAsync(x => x.Type == type, ct);

        if (row is null)
            db.Set<DinkTypeWebhookRow>().Add(new DinkTypeWebhookRow { Type = type, WebhookUrl = webhookUrl, Drop = drop });
        else
        {
            row.WebhookUrl = webhookUrl;
            row.Drop = drop;
        }

        await db.SaveChangesAsync(ct);
    }
}
