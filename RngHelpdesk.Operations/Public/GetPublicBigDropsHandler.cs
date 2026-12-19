using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Public;

public sealed class GetPublicBigDropsHandler(IBigDropStore drops, IItemIconStore icons, IUserSummaryReadStore users,
    IItemIconFetcher? fetcher = null)
    : IQueryHandler<GetPublicBigDropsQuery, GetPublicBigDropsResponse>
{
    public async Task<QueryResult<GetPublicBigDropsResponse>> Handle(
        GetPublicBigDropsQuery query, CancellationToken cancellationToken = default)
    {
        var shown = await drops.GetLatestAsync(GetPublicBigDropsQuery.Count, cancellationToken);

        var ids = shown.Select(d => d.ItemId).Distinct().ToList();
        var stored = await icons.GetStoredIdsAsync(ids, cancellationToken);

        // Backfilled drops never had their icon fetched: fetch it now, once, so the next request serves it.
        if (fetcher is not null && stored.Count < ids.Count)
        {
            var filled = new HashSet<int>(stored);

            foreach (var drop in shown.DistinctBy(d => d.ItemId).Where(d => !stored.Contains(d.ItemId)))
            {
                try
                {
                    if (await fetcher.FetchAsync(drop.ItemId, drop.ItemName, cancellationToken) is { } icon)
                    {
                        await icons.SaveAsync(drop.ItemId, icon, cancellationToken);
                        filled.Add(drop.ItemId);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    CommandHandler.OnUnexpectedException?.Invoke(ex);
                }
            }

            stored = filled;
        }

        var items = new List<PublicBigDropItem>();

        foreach (var drop in shown)
        {
            var user = await users.GetByRunescapeUsernameAsync(drop.Rsn, cancellationToken);

            items.Add(new PublicBigDropItem(
                drop.Rsn, user is { IsActive: true } ? user.Rank : null, drop.ItemId, drop.ItemName, drop.Quantity,
                drop.PriceEach, drop.Source, drop.RecordedUtc, stored.Contains(drop.ItemId)));
        }

        return QueryResult<GetPublicBigDropsResponse>.Ok(new GetPublicBigDropsResponse
        {
            Drops = items
        });
    }
}
