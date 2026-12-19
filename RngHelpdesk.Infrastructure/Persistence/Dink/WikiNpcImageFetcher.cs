using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>Downloads an NPC's image from the OSRS Wiki by name (<c>images/Vorkath.png</c>), else its chathead.</summary>
public sealed class WikiNpcImageFetcher(HttpClient http) : INpcImageFetcher
{
    private const int MaxBytes = 300_000;

    public async Task<NpcImage?> FetchAsync(string npcName, CancellationToken ct = default)
    {
        var file = string.Join('_', npcName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (file.Length == 0)
            return null;

        return await DownloadAsync(Url(file), ct) ?? await DownloadAsync(Url(file + "_chathead"), ct);
    }

    private static string Url(string file) => $"https://oldschool.runescape.wiki/images/{Uri.EscapeDataString(file)}.png";

    private async Task<NpcImage?> DownloadAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "image/png")
                return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(ct);

            return bytes.Length is > 0 and <= MaxBytes ? new NpcImage(bytes, "image/png") : null;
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
}
