using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Public;

/// <summary>
/// The month's best single drop per member (calendar month, UTC): top <see cref="GetPublicLootHiscoresQuery.Count"/> by
/// stack value, the earlier drop winning a tie. A member's RSNs count as one member; an unlinked RSN counts on its own.
/// </summary>
public sealed class GetPublicLootHiscoresHandler(
    IBigDropStore drops, IItemIconStore icons, IUserSummaryReadStore users, TimeProvider clock)
    : IQueryHandler<GetPublicLootHiscoresQuery, GetPublicLootHiscoresResponse>
{
    public async Task<QueryResult<GetPublicLootHiscoresResponse>> Handle(
        GetPublicLootHiscoresQuery query, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var start = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var inMonth = await drops.GetInRangeAsync(start, start.AddMonths(1), cancellationToken);

        var ranked = new List<(BigDropItem Drop, UserSummaryReadModel? User)>();

        foreach (var drop in inMonth)
            ranked.Add((drop, await users.GetByRunescapeUsernameAsync(drop.Rsn, cancellationToken)));

        var best = ranked
            .OrderByDescending(x => x.Drop.Quantity * x.Drop.PriceEach)
            .ThenBy(x => x.Drop.RecordedUtc).ThenBy(x => x.Drop.Id)
            .DistinctBy(x => x.User is null ? "rsn:" + x.Drop.Rsn.ToLowerInvariant() : "id:" + x.User.UserId)
            .Take(GetPublicLootHiscoresQuery.Count)
            .ToList();

        var stored = await icons.GetStoredIdsAsync(best.Select(x => x.Drop.ItemId).Distinct().ToList(), cancellationToken);

        return QueryResult<GetPublicLootHiscoresResponse>.Ok(new GetPublicLootHiscoresResponse
        {
            MonthStartUtc = start,
            Entries = best.Select(x => new PublicBigDropItem(
                x.Drop.Rsn, x.User is { IsActive: true } ? x.User.Rank : null, x.Drop.ItemId, x.Drop.ItemName,
                x.Drop.Quantity, x.Drop.PriceEach, x.Drop.Source, x.Drop.RecordedUtc, stored.Contains(x.Drop.ItemId))).ToList()
        });
    }
}
