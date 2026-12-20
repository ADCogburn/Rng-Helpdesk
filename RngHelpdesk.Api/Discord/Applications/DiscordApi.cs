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

    /// <summary>Posts a message with one file attached (referenced from the message as attachment://fileName).</summary>
    Task<PostedMessage> PostChannelMessageWithFileAsync(
        string channelId, JsonObject message, string fileName, byte[] file, string contentType, CancellationToken ct);

    /// <summary>Downloads a Discord CDN attachment; null when it is not an allowed host, not an image, too large or unreachable.</summary>
    Task<DownloadedImage?> DownloadImageAsync(string url, CancellationToken ct);

    /// <summary>Replaces the message an interaction answered (its ephemeral reply, or the message a button sits on).</summary>
    Task EditOriginalResponseAsync(string interactionToken, JsonObject message, CancellationToken ct);

    /// <summary>Sends a private (ephemeral) follow-up to whoever triggered the interaction.</summary>
    Task FollowUpAsync(string interactionToken, string content, CancellationToken ct);

    /// <summary>Sends a direct message; false when the user has DMs closed or the call fails.</summary>
    Task<bool> TrySendDirectMessageAsync(ulong userId, string content, CancellationToken ct);
}

public sealed record PostedMessage(string Id, string? FirstAttachmentUrl);

public sealed record DownloadedImage(byte[] Bytes, string ContentType);

public sealed class DiscordApi(HttpClient http, IOptions<DiscordOptions> options, ILogger<DiscordApi> logger) : IDiscordApi
{
    public async Task<string> PostChannelMessageAsync(string channelId, JsonObject message, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, $"channels/{channelId}/messages", message, ct);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<JsonObject>(ct);
        return created?["id"]?.GetValue<string>() ?? "";
    }

    public async Task<PostedMessage> PostChannelMessageWithFileAsync(
        string channelId, JsonObject message, string fileName, byte[] file, string contentType, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(message.ToJsonString(), System.Text.Encoding.UTF8, "application/json"), "payload_json");
        var part = new ByteArrayContent(file);
        part.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(part, "files[0]", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"channels/{channelId}/messages") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", options.Value.BotToken);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<JsonObject>(ct);
        return new PostedMessage(
            created?["id"]?.GetValue<string>() ?? "",
            created?["attachments"]?.AsArray().FirstOrDefault()?["url"]?.GetValue<string>());
    }

    private const int MaxImageBytes = 8 * 1024 * 1024;
    private static readonly string[] CdnHosts = ["cdn.discordapp.com", "media.discordapp.net"];

    public async Task<DownloadedImage?> DownloadImageAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !CdnHosts.Contains(uri.Host))
            return null;

        try
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) return null;
            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (contentType is null || !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return null;
            if (response.Content.Headers.ContentLength > MaxImageBytes) return null;

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                buffer.Write(chunk, 0, read);
                if (buffer.Length > MaxImageBytes) return null;
            }
            return new DownloadedImage(buffer.ToArray(), contentType);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not download a Discord attachment.");
            return null;
        }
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
