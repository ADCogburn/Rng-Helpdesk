using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using RngHelpdesk.Contracts.Events;

namespace RngHelpdesk.Infrastructure.Persistence.Events;

/// <summary>Wise Old Man API v2 over HTTP. Any failure surfaces as <see cref="WomException"/>.</summary>
public sealed class HttpWomClient(HttpClient http, IOptions<WomOptions> options) : IWomClient
{
    private WomOptions Options => options.Value;

    public bool LinksToGroup => Options.GroupId is not null && !string.IsNullOrWhiteSpace(Options.GroupVerificationCode);

    public async Task<WomCompetition> CreateAsync(WomCompetitionSpec spec, CancellationToken ct = default)
    {
        var body = await SendAsync(HttpMethod.Post, "competitions", Spec(spec, null), ct);
        var id = body?["competition"]?["id"]?.GetValue<long>() ?? body?["id"]?.GetValue<long>();
        var code = body?["verificationCode"]?.GetValue<string>() ?? body?["competition"]?["verificationCode"]?.GetValue<string>();

        if (id is null || string.IsNullOrEmpty(code))
            throw new WomException("Wise Old Man's answer to creating the competition had no id or verification code.");

        return new WomCompetition(id.Value, code);
    }

    public Task EditAsync(long id, string verificationCode, WomCompetitionSpec spec, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"competitions/{id}", Spec(spec, verificationCode), ct);

    public async Task DeleteAsync(long id, string verificationCode, CancellationToken ct = default)
    {
        try
        {
            await SendAsync(HttpMethod.Delete, $"competitions/{id}", new JsonObject { ["verificationCode"] = verificationCode }, ct);
        }
        catch (WomNotFoundException)
        {
        }
    }

    public Task UpdateAllAsync(long id, string verificationCode, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, $"competitions/{id}/update-all", new JsonObject { ["verificationCode"] = verificationCode }, ct);

    public async Task<IReadOnlyList<WomParticipation>> GetParticipationsAsync(long id, IReadOnlyList<string> metrics, CancellationToken ct = default)
    {
        var query = string.Join("&", metrics.Select(m => $"metrics={Uri.EscapeDataString(m)}"));
        var body = await SendAsync(HttpMethod.Get, $"competitions/{id}?{query}", null, ct);
        var result = new List<WomParticipation>();

        foreach (var p in body?["participations"]?.AsArray() ?? [])
        {
            var name = p?["player"]?["username"]?.GetValue<string>();

            if (name is null)
                continue;

            var byMetric = new Dictionary<string, long>();

            foreach (var d in p?["deltas"]?.AsArray() ?? [])
            {
                if (d?["metric"]?.GetValue<string>() is { } metric && metrics.Contains(metric))
                    byMetric[metric] = Math.Max(0, (long)(d["values"]?["gained"]?.GetValue<double>() ?? 0));
            }

            // Scoring without one of the metrics would award the wrong points.
            if (metrics.Any(m => !byMetric.ContainsKey(m)))
                throw new WomException("Wise Old Man's answer for the competition left out a metric.");

            result.Add(new WomParticipation(name, byMetric.Values.Sum(), byMetric));
        }

        return result;
    }

    public async Task<IReadOnlyList<WomValuePoint>> GetTimelineAsync(string username, string metric, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default)
    {
        var url = $"players/{Uri.EscapeDataString(username)}/snapshots/timeline?metric={Uri.EscapeDataString(metric)}" +
                  $"&startDate={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}&endDate={Uri.EscapeDataString(to.UtcDateTime.ToString("O"))}";
        var body = await SendAsync(HttpMethod.Get, url, null, ct);
        var result = new List<WomValuePoint>();

        foreach (var p in body?.AsArray() ?? [])
        {
            if (p?["date"]?.GetValue<DateTimeOffset>() is { } at && p["value"]?.GetValue<double>() is { } value)
                result.Add(new WomValuePoint(at, (long)value));
        }

        return result;
    }

    public async Task<long> GetOverallGainedAsync(string username, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default)
    {
        var url = $"players/{Uri.EscapeDataString(username)}/gained" +
                  $"?startDate={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}&endDate={Uri.EscapeDataString(to.UtcDateTime.ToString("O"))}";

        try
        {
            var body = await SendAsync(HttpMethod.Get, url, null, ct);
            return (long)(body?["data"]?["skills"]?["overall"]?["experience"]?["gained"]?.GetValue<double>() ?? 0);
        }
        catch (WomNotFoundException)
        {
            return 0;
        }
    }

    private JsonObject Spec(WomCompetitionSpec s, string? code)
    {
        var body = new JsonObject
        {
            ["title"] = s.Title,
            // Never send the deprecated "metric" too: on an edit Wise Old Man lets it override this list.
            ["metrics"] = new JsonArray(s.Metrics.Select(m => (JsonNode)JsonValue.Create(m)!).ToArray()),
            ["startsAt"] = s.StartsAt.UtcDateTime.ToString("O"),
            ["endsAt"] = s.EndsAt.UtcDateTime.ToString("O"),
        };

        if (LinksToGroup)
        {
            body["groupId"] = Options.GroupId;
            body["groupVerificationCode"] = Options.GroupVerificationCode;
        }
        else
        {
            body["participants"] = new JsonArray(s.Participants.Select(p => (JsonNode)JsonValue.Create(p)!).ToArray());
        }

        if (code is not null)
            body["verificationCode"] = code;

        return body;
    }

    private async Task<JsonNode?> SendAsync(HttpMethod method, string url, JsonNode? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);

            if (!string.IsNullOrWhiteSpace(Options.ApiKey))
                request.Headers.TryAddWithoutValidation("x-api-key", Options.ApiKey);

            if (body is not null)
                request.Content = JsonContent.Create(body);

            using var response = await http.SendAsync(request, ct);
            var text = await response.Content.ReadAsStringAsync(ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new WomNotFoundException();

            if (!response.IsSuccessStatusCode)
                throw new WomException($"Wise Old Man answered {(int)response.StatusCode}: {Truncate(Message(text))}");

            return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or FormatException
                                   && ex is not OperationCanceledException { CancellationToken.IsCancellationRequested: true })
        {
            throw new WomException($"Wise Old Man could not be reached: {Truncate(ex.Message)}", ex);
        }
    }

    private static string Message(string text)
    {
        try
        {
            return JsonNode.Parse(text)?["message"]?.GetValue<string>() ?? text;
        }
        catch (JsonException)
        {
            return text;
        }
    }

    private static string Truncate(string s) => s.Length <= 300 ? s : s[..300];

    private sealed class WomNotFoundException() : WomException("Wise Old Man does not have that competition or player.");
}
