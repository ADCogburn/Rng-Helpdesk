using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace RngHelpdesk.Api.Discord.Applications;

/// <summary>The few Discord REST calls the application flow needs, made with the bot token.</summary>
public interface IDiscordApi
{
    /// <summary>Posts a message to a channel and returns its id.</summary>
    Task<string> PostChannelMessageAsync(string channelId, JsonObject message, CancellationToken ct);

    /// <summary>Replaces the message an interaction answered (its ephemeral reply, or the message a button sits on).</summary>
    Task EditOriginalResponseAsync(string interactionToken, JsonObject message, CancellationToken ct);

    /// <summary>Sends a private (ephemeral) follow-up to whoever triggered the interaction.</summary>
    Task FollowUpAsync(string interactionToken, string content, CancellationToken ct);

    /// <summary>Sends a direct message; false when the user has DMs closed or the call fails.</summary>
    Task<bool> TrySendDirectMessageAsync(ulong userId, string content, CancellationToken ct);
}

public sealed class DiscordApi(HttpClient http, IOptions<DiscordOptions> options, ILogger<DiscordApi> logger) : IDiscordApi
{
    public async Task<string> PostChannelMessageAsync(string channelId, JsonObject message, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, $"channels/{channelId}/messages", message, ct);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<JsonObject>(ct);
        return created?["id"]?.GetValue<string>() ?? "";
    }

    public async Task EditOriginalResponseAsync(string interactionToken, JsonObject message, CancellationToken ct)
    {
        // The interaction token is the credential here; no bot header is needed, but it is harmless.
        using var response = await SendAsync(
            HttpMethod.Patch, $"webhooks/{options.Value.ApplicationId}/{interactionToken}/messages/@original", message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task FollowUpAsync(string interactionToken, string content, CancellationToken ct)
    {
        using var response = await SendAsync(
            HttpMethod.Post, $"webhooks/{options.Value.ApplicationId}/{interactionToken}",
            new JsonObject { ["content"] = content, ["flags"] = 64 }, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<bool> TrySendDirectMessageAsync(ulong userId, string content, CancellationToken ct)
    {
        try
        {
            using var channelResponse = await SendAsync(
                HttpMethod.Post, "users/@me/channels", new JsonObject { ["recipient_id"] = userId.ToString() }, ct);
            channelResponse.EnsureSuccessStatusCode();
            var dmChannel = (await channelResponse.Content.ReadFromJsonAsync<JsonObject>(ct))?["id"]?.GetValue<string>();
            if (dmChannel is null) return false;

            using var messageResponse = await SendAsync(
                HttpMethod.Post, $"channels/{dmChannel}/messages", new JsonObject { ["content"] = content }, ct);
            messageResponse.EnsureSuccessStatusCode();
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not DM Discord user {UserId}.", userId);
            return false;
        }
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, JsonObject body, CancellationToken ct)
    {
        var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", options.Value.BotToken);
        return http.SendAsync(request, ct);
    }
}
