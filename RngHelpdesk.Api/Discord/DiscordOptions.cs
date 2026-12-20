namespace RngHelpdesk.Api.Discord;

/// <summary>The Discord application's settings. The interactions endpoint is off until all three are set.</summary>
public sealed class DiscordOptions
{
    public string PublicKey { get; set; } = "";
    public string ApplicationId { get; set; } = "";
    public string BotToken { get; set; } = "";

    /// <summary>The admin-only channel where /apply applications are posted. /apply is off while it is unset.</summary>
    public string ReviewChannelId { get; set; } = "";

    /// <summary>The channel the monthly newsletter is posted to. Newsletter drafts are off while it is unset.</summary>
    public string NewsChannelId { get; set; } = "";

    /// <summary>The server where clan events are created as Discord scheduled events. They are off while it is unset.</summary>
    public string GuildId { get; set; } = "";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(PublicKey)
        && !string.IsNullOrWhiteSpace(ApplicationId)
        && !string.IsNullOrWhiteSpace(BotToken);
}
