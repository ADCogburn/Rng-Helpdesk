using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>Downloads an item's inventory icon from the OSRS Wiki by item name (<c>images/Abyssal_whip.png</c>).</summary>
public sealed class WikiItemIconFetcher(HttpClient http) : IItemIconFetcher
{
    private const int MaxBytes = 100_000;

    public async Task<ItemIcon?> FetchAsync(int itemId, string itemName, CancellationToken ct = default)
        => await DownloadAsync(FileUrl(itemName), ct)
           ?? await DownloadAsync($"https://static.runelite.net/cache/item/icon/{itemId}.png", ct);

    private async Task<ItemIcon?> DownloadAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "image/png")
                return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(ct);

            return bytes.Length is > 0 and <= MaxBytes ? new ItemIcon(bytes, "image/png") : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>The wiki's file name for an item: first letter capitalised, spaces as underscores.</summary>
    public static string FileUrl(string itemName)
    {
        var name = itemName.Trim().Replace(' ', '_');
        name = char.ToUpperInvariant(name[0]) + name[1..];
        return $"https://oldschool.runescape.wiki/images/{Uri.EscapeDataString(name)}.png";
    }
}
