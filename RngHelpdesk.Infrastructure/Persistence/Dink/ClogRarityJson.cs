using System.Text.Json;
using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>Reads osrs-collection-log-data's <c>collection-log.json</c>: an object keyed by item id, each with <c>name</c>, <c>tabs</c> and <c>comp</c> (% of players).</summary>
public static class ClogRarityJson
{
    public static IReadOnlyList<ClogRarity> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);

        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a JSON object keyed by item id.");

        var items = new Dictionary<int, ClogRarity>();

        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (!int.TryParse(p.Name, out var id) || p.Value.ValueKind != JsonValueKind.Object)
                continue;

            var name = p.Value.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()?.Trim() : null;

            if (string.IsNullOrEmpty(name)
                || !p.Value.TryGetProperty("comp", out var c) || c.ValueKind != JsonValueKind.Number || !c.TryGetDouble(out var comp))
                continue;

            var tab = p.Value.TryGetProperty("tabs", out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() > 0
                      && t[0].ValueKind == JsonValueKind.String
                ? t[0].GetString() ?? ""
                : "";

            items[id] = new ClogRarity(id, name, tab, comp);
        }

        return items.Values.ToList();
    }
}
