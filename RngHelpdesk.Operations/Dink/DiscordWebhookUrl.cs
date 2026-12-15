namespace RngHelpdesk.Operations.Dink;

/// <summary>Only real Discord webhook URLs are accepted, so a stored URL cannot point the relay at another host.</summary>
public static class DiscordWebhookUrl
{
    private static readonly string[] Hosts = ["discord.com", "discordapp.com", "ptb.discord.com", "canary.discord.com"];

    public static bool IsValid(string? url)
        => Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
           && uri.Scheme == Uri.UriSchemeHttps
           && uri.IsDefaultPort
           && string.IsNullOrEmpty(uri.UserInfo)
           && Hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase)
           && uri.AbsolutePath.StartsWith("/api/webhooks/", StringComparison.Ordinal);

    /// <summary>Keeps the webhook id and hides its secret token: <c>https://discord.com/api/webhooks/123/••••</c>.</summary>
    public static string Mask(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return "";

        var parts = url.Trim().Split('/');
        return parts.Length < 2 ? "••••" : string.Join('/', parts[..^1]) + "/••••";
    }
}
