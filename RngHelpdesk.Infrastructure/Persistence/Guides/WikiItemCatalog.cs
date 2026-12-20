using System.Text.Json;
using RngHelpdesk.Contracts.Guides;

namespace RngHelpdesk.Infrastructure.Persistence.Guides;

/// <summary>
/// Searches OSRS items by name using the OSRS Wiki's item mapping (every tradeable item, id and name). The list is
/// fetched once and kept for a day; a failed fetch returns null and is tried again on the next search.
/// </summary>
public sealed class WikiItemCatalog(HttpClient http) : IItemCatalog
{
    public const string MappingUrl = "https://prices.runescape.wiki/api/v1/osrs/mapping";
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(1);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static IReadOnlyList<GuideItemMatch>? _items;
    private static DateTimeOffset _loadedUtc;

    public async Task<IReadOnlyList<GuideItemMatch>?> SearchAsync(string term, int max, CancellationToken ct = default)
    {
        var items = await LoadAsync(ct);
        return items is null ? null : Match(items, term, max);
    }

    /// <summary>Names starting with the term first, then names containing it; each group alphabetical.</summary>
    public static IReadOnlyList<GuideItemMatch> Match(IEnumerable<GuideItemMatch> items, string term, int max) =>
        items.Where(i => i.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => i.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .ToList();

    /// <summary>Reads the mapping's JSON array of <c>{ id, name, ... }</c>.</summary>
    public static IReadOnlyList<GuideItemMatch> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var items = new List<GuideItemMatch>();
        foreach (var e in doc.RootElement.EnumerateArray())
            if (e.TryGetProperty("id", out var id) && id.TryGetInt32(out var itemId)
                && e.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } text)
                items.Add(new GuideItemMatch(itemId, text));

        return items;
    }

    private async Task<IReadOnlyList<GuideItemMatch>?> LoadAsync(CancellationToken ct)
    {
        if (_items is not null && DateTimeOffset.UtcNow - _loadedUtc < MaxAge)
            return _items;

        await Gate.WaitAsync(ct);
        try
        {
            if (_items is not null && DateTimeOffset.UtcNow - _loadedUtc < MaxAge)
                return _items;

            using var response = await http.GetAsync(MappingUrl, ct);
            if (!response.IsSuccessStatusCode)
                return _items;

            _items = Parse(await response.Content.ReadAsStringAsync(ct));
            _loadedUtc = DateTimeOffset.UtcNow;
            return _items;
        }
        catch (Exception e) when ((e is HttpRequestException or JsonException or TaskCanceledException) && !ct.IsCancellationRequested)
        {
            return _items; // stale list if we have one, else null
        }
        finally
        {
            Gate.Release();
        }
    }
}
