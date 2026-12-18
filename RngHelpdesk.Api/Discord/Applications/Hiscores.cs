using System.Net;
using System.Text.Json.Nodes;

namespace RngHelpdesk.Api.Discord.Applications;

public enum HiscoreStatus { Found, NotFound, Unavailable }

public sealed record HiscoreLookup(HiscoreStatus Status, int TotalLevel = 0, long TotalXp = 0);

public interface IHiscoresClient
{
    Task<HiscoreLookup> LookupAsync(string rsn, CancellationToken ct);
}

/// <summary>Reads the Old School hiscores. A player missing from them (or never ranked) is NotFound.</summary>
public sealed class OsrsHiscoresClient(HttpClient http, ILogger<OsrsHiscoresClient> logger) : IHiscoresClient
{
    public async Task<HiscoreLookup> LookupAsync(string rsn, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync($"index_lite.json?player={Uri.EscapeDataString(rsn)}", ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new HiscoreLookup(HiscoreStatus.NotFound);
            response.EnsureSuccessStatusCode();

            var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct));
            var overall = json?["skills"]?.AsArray().FirstOrDefault(s => s?["name"]?.GetValue<string>() == "Overall");
            return overall is null
                ? new HiscoreLookup(HiscoreStatus.Unavailable)
                : new HiscoreLookup(HiscoreStatus.Found, overall["level"]?.GetValue<int>() ?? 0, overall["xp"]?.GetValue<long>() ?? 0);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Hiscores lookup failed for {Rsn}.", rsn);
            return new HiscoreLookup(HiscoreStatus.Unavailable);
        }
    }
}
