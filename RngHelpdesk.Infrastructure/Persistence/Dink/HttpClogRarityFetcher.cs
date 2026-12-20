using System.Text.Json;
using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>Downloads the rarity file from osrs-collection-log-data's <c>data</c> branch.</summary>
public sealed class HttpClogRarityFetcher(HttpClient http) : IClogRarityFetcher
{
    public const string Url = "https://raw.githubusercontent.com/TimHeessels/osrs-collection-log-data/data/collection-log.json";

    public async Task<IReadOnlyList<ClogRarity>?> FetchAsync(CancellationToken ct = default)
    {
        try
        {
            var json = await http.GetStringAsync(Url, ct);
            var items = ClogRarityJson.Parse(json);
            return items.Count == 0 ? null : items;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
