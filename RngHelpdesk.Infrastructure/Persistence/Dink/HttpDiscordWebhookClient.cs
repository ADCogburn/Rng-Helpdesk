using System.Net.Http.Headers;
using System.Text;
using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>Posts to a Discord webhook once. Retrying is the caller's job.</summary>
public sealed class HttpDiscordWebhookClient(HttpClient http) : IDiscordWebhookClient
{
    public async Task<DiscordSendResult> SendAsync(
        string webhookUrl, string payloadJson, byte[]? screenshot, string? screenshotFileName, CancellationToken ct = default)
    {
        try
        {
            using var content = BuildContent(payloadJson, screenshot, screenshotFileName);
            using var response = await http.PostAsync(webhookUrl, content, ct);

            return response.IsSuccessStatusCode
                ? DiscordSendResult.Ok()
                : DiscordSendResult.Fail($"Discord answered {(int)response.StatusCode}");
        }
        catch (HttpRequestException ex)
        {
            return DiscordSendResult.Fail($"Discord request failed: {ex.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return DiscordSendResult.Fail("Discord request timed out");
        }
    }

    private static HttpContent BuildContent(string payloadJson, byte[]? screenshot, string? fileName)
    {
        if (screenshot is not { Length: > 0 })
            return new StringContent(payloadJson, Encoding.UTF8, "application/json");

        var form = new MultipartFormDataContent
        {
            { new StringContent(payloadJson, Encoding.UTF8, "application/json"), "payload_json" }
        };

        var file = new ByteArrayContent(screenshot);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "files[0]", string.IsNullOrWhiteSpace(fileName) ? "image.png" : Path.GetFileName(fileName));

        return form;
    }
}
