using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresDinkRoutingStore(AppDbContext db) : IDinkRoutingStore
{
    public async Task<DinkRouting> GetAsync(CancellationToken ct = default)
    {
        var channels = await db.Set<DinkChannelRow>().AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new DinkChannel(x.Id, x.Name, x.WebhookUrl, x.IsPrimary))
            .ToListAsync(ct);

        var types = await db.Set<DinkTypeRouteRow>().AsNoTracking().OrderBy(x => x.Type)
            .Select(x => new DinkTypeRoute(x.Type, x.ChannelId))
            .ToListAsync(ct);

        return new DinkRouting(channels, types);
    }

    public async Task<int> AddChannelAsync(string name, string webhookUrl, CancellationToken ct = default)
    {
        var row = new DinkChannelRow { Name = name, WebhookUrl = webhookUrl };
        db.Set<DinkChannelRow>().Add(row);
        await db.SaveChangesAsync(ct);
        return row.Id;
    }

    public async Task<bool> UpdateChannelAsync(int id, string name, string webhookUrl, CancellationToken ct = default)
    {
        var row = await db.Set<DinkChannelRow>().SingleOrDefaultAsync(x => x.Id == id, ct);

        if (row is null)
            return false;

        row.Name = name;
        row.WebhookUrl = webhookUrl;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task SetTypeRouteAsync(string type, int? channelId, CancellationToken ct = default)
    {
        var row = await db.Set<DinkTypeRouteRow>().SingleOrDefaultAsync(x => x.Type == type, ct);

        if (row is null)
            db.Set<DinkTypeRouteRow>().Add(new DinkTypeRouteRow { Type = type, ChannelId = channelId });
        else
            row.ChannelId = channelId;

        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveTypeRouteAsync(string type, CancellationToken ct = default)
        => await db.Set<DinkTypeRouteRow>().Where(x => x.Type == type).ExecuteDeleteAsync(ct);
}
