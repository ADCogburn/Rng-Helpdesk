using System.Text.Json;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

/// <summary>
/// Reads the items of a Dink LOOT payload (<c>extra.items</c>, each with id, quantity, priceEach, name; <c>extra.source</c>),
/// stores every item whose stack (quantity x priceEach) is worth at least <see cref="BigDrops.MinimumStackValue"/> and downloads the icon of any item that has none yet.
/// A failed icon download is skipped; nothing here throws.
/// </summary>
public sealed class BigDropRecorder(IBigDropStore drops, IItemIconStore icons, IItemIconFetcher fetcher) : IBigDropRecorder
{
    public async Task RecordAsync(string rsn, string payloadJson, DateTimeOffset now, CancellationToken ct = default)
    {
        try
        {
            var found = Extract(rsn, payloadJson, now);

            if (found.Count == 0)
                return;

            await drops.AddAsync(found, ct);

            foreach (var item in found.DistinctBy(d => d.ItemId))
                await TryStoreIconAsync(item, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            CommandHandler.OnUnexpectedException?.Invoke(ex);
        }
    }

    public static IReadOnlyList<NewBigDrop> Extract(string rsn, string payloadJson, DateTimeOffset now)
    {
        using var doc = JsonDocument.Parse(payloadJson);

        if (doc.RootElement.ValueKind != JsonValueKind.Object
            || !doc.RootElement.TryGetProperty("extra", out var extra)
            || extra.ValueKind != JsonValueKind.Object
            || !extra.TryGetProperty("items", out var items)
            || items.ValueKind != JsonValueKind.Array)
            return [];

        var source = extra.TryGetProperty("source", out var s) && s.ValueKind == JsonValueKind.String
            ? s.GetString()?.Trim()
            : null;

        var result = new List<NewBigDrop>();

        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !TryGetLong(item, "id", out var id) || id <= 0 || id > int.MaxValue
                || !TryGetLong(item, "priceEach", out var price) || price <= 0)
                continue;

            var quantity = TryGetLong(item, "quantity", out var q) && q is > 0 and <= int.MaxValue ? (int)q : 1;

            if (price * quantity < BigDrops.MinimumStackValue)
                continue;

            var name = item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;

            if (string.IsNullOrWhiteSpace(name))
                continue;

            result.Add(new NewBigDrop(now, rsn, (int)id, name.Trim(), quantity, price,
                string.IsNullOrWhiteSpace(source) ? null : source));
        }

        return result;
    }

    private static bool TryGetLong(JsonElement obj, string name, out long value)
    {
        value = 0;
        return obj.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out value);
    }

    private async Task TryStoreIconAsync(NewBigDrop item, CancellationToken ct)
    {
        try
        {
            if (await icons.ExistsAsync(item.ItemId, ct))
                return;

            if (await fetcher.FetchAsync(item.ItemId, item.ItemName, ct) is { } icon)
                await icons.SaveAsync(item.ItemId, icon, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            CommandHandler.OnUnexpectedException?.Invoke(ex);
        }
    }
}
