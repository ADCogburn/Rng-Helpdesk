using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Public;

public sealed class GetPublicBigDropsHandler(IBigDropStore drops, IItemIconStore icons, IUserSummaryReadStore users)
    : IQueryHandler<GetPublicBigDropsQuery, GetPublicBigDropsResponse>
{
    public async Task<QueryResult<GetPublicBigDropsResponse>> Handle(
        GetPublicBigDropsQuery query, CancellationToken cancellationToken = default)
    {
        var shown = await drops.GetLatestAsync(GetPublicBigDropsQuery.Count, cancellationToken);

        var stored = await icons.GetStoredIdsAsync(shown.Select(d => d.ItemId).Distinct().ToList(), cancellationToken);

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
