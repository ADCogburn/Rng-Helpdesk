using System.Text.Json;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Public;

/// <summary>
/// The month's rarest collection log item per member (calendar month, UTC): top <see cref="GetPublicClogHiscoresQuery.Count"/> by the
/// lowest "% of players who have it", the earlier log winning a tie. Items resolve by id, else by name; one with no rarity row is skipped.
/// A member's RSNs count as one member; an unlinked RSN counts on its own.
/// </summary>
public sealed class GetPublicClogHiscoresHandler(
    IDinkClogStore log, IClogRarityStore rarity, IItemIconStore icons, IUserSummaryReadStore users, TimeProvider clock,
    IItemIconFetcher? fetcher = null)
    : IQueryHandler<GetPublicClogHiscoresQuery, GetPublicClogHiscoresResponse>
{
    private sealed record Entry(ClogLogItem Log, ClogRarity Item, string? Source);

    public async Task<QueryResult<GetPublicClogHiscoresResponse>> Handle(
        GetPublicClogHiscoresQuery query, CancellationToken cancellationToken = default)
    {
        var (start, end) = MonthWindow.Of(query.Month ?? clock.GetUtcNow());
        var inMonth = await log.GetCollectionsInRangeAsync(start, end, cancellationToken);

        if (inMonth.Count == 0)
            return QueryResult<GetPublicClogHiscoresResponse>.Ok(new GetPublicClogHiscoresResponse { MonthStartUtc = start });

        var all = await rarity.GetAllAsync(cancellationToken);
        var byId = all.ToDictionary(x => x.ItemId);
        var byName = all.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.CompletionPercent).First(), StringComparer.OrdinalIgnoreCase);

        var ranked = new List<(Entry Entry, UserSummaryReadModel? User)>();

        foreach (var item in inMonth)
        {
            var (id, name, source) = Parse(item.PayloadJson);
            var found = id is { } i && byId.TryGetValue(i, out var byIdHit) ? byIdHit
                : name is not null && byName.TryGetValue(name, out var byNameHit) ? byNameHit
                : null;

            if (found is null)
                continue;

            ranked.Add((new Entry(item, found, source), await users.GetByRunescapeUsernameAsync(item.Rsn, cancellationToken)));
        }

        var best = ranked
            .OrderBy(x => x.Entry.Item.CompletionPercent)
            .ThenBy(x => x.Entry.Log.ReceivedUtc).ThenBy(x => x.Entry.Log.Id)
            .DistinctBy(x => x.User is null ? "rsn:" + x.Entry.Log.Rsn.ToLowerInvariant() : "id:" + x.User.UserId)
            .Take(GetPublicClogHiscoresQuery.Count)
            .ToList();

        var ids = best.Select(x => x.Entry.Item.ItemId).Distinct().ToList();
        var stored = await icons.GetStoredIdsAsync(ids, cancellationToken);

        // Same lazy download as big drops: fetch a missing icon once so the next request serves it.
        if (fetcher is not null && stored.Count < ids.Count)
        {
            var filled = new HashSet<int>(stored);

            foreach (var x in best.DistinctBy(x => x.Entry.Item.ItemId).Where(x => !stored.Contains(x.Entry.Item.ItemId)))
            {
                try
                {
                    if (await fetcher.FetchAsync(x.Entry.Item.ItemId, x.Entry.Item.Name, cancellationToken) is { } icon)
                    {
                        await icons.SaveAsync(x.Entry.Item.ItemId, icon, cancellationToken);
                        filled.Add(x.Entry.Item.ItemId);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    CommandHandler.OnUnexpectedException?.Invoke(ex);
                }
            }

            stored = filled;
        }

        return QueryResult<GetPublicClogHiscoresResponse>.Ok(new GetPublicClogHiscoresResponse
        {
            MonthStartUtc = start,
            Entries = best.Select(x => new PublicClogItem(
                x.Entry.Log.Rsn, x.User is { IsActive: true } ? x.User.Rank : null, x.Entry.Item.ItemId, x.Entry.Item.Name,
                x.Entry.Item.CompletionPercent, x.Entry.Source, x.Entry.Log.ReceivedUtc, stored.Contains(x.Entry.Item.ItemId))).ToList()
        });
    }

    /// <summary>Reads <c>extra.itemId</c>, <c>extra.itemName</c> and <c>extra.dropperName</c> from a COLLECTION payload.</summary>
    public static (int? ItemId, string? ItemName, string? Source) Parse(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return (null, null, null);

        try
        {
            using var doc = JsonDocument.Parse(payloadJson);

            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("extra", out var extra) || extra.ValueKind != JsonValueKind.Object)
                return (null, null, null);

            int? id = extra.TryGetProperty("itemId", out var i) && i.ValueKind == JsonValueKind.Number && i.TryGetInt32(out var v) && v > 0 ? v : null;
            return (id, Text(extra, "itemName"), Text(extra, "dropperName"));
        }
        catch (JsonException)
        {
            return (null, null, null);
        }
    }

    private static string? Text(JsonElement extra, string name)
        => extra.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.String && e.GetString()?.Trim() is { Length: > 0 } s ? s : null;
}
