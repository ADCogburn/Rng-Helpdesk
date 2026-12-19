using RngHelpdesk.Api.Discord.Applications;

namespace RngHelpdesk.Api.Discord;

/// <summary>
/// Sends a member their sign-in name and temporary password by Discord DM. Shared by the /apply approval and staff
/// password resets. The password is only ever put in the message; it is never logged, and callers log just the outcome.
/// </summary>
public static class CredentialDirectMessage
{
    public const string SignInUrl = "https://rnghelpdesk.com/login";

    public static string Compose(string intro, string signInName, string temporaryPassword) =>
        $"{intro}\n\n" +
        $"**Sign-in name:** `{signInName}`\n" +
        $"**Temporary password:** `{temporaryPassword}`\n" +
        $"**Sign in:** {SignInUrl}\n\n" +
        "You'll be asked to choose a new password the first time you sign in.";

    /// <summary>True when the DM was delivered; false when the member's DMs are closed or Discord failed.</summary>
    public static Task<bool> TrySendAsync(
        IDiscordApi api, ulong discordId, string intro, string signInName, string temporaryPassword, CancellationToken ct) =>
        api.TrySendDirectMessageAsync(discordId, Compose(intro, signInName, temporaryPassword), ct);

    /// <summary>What the reviewer sees (ephemeral) when the DM could not be delivered, so they can pass it on by hand.</summary>
    public static string ManualHandoff(string who, string signInName, string temporaryPassword) =>
        $"I couldn't DM {who}. Pass these on by hand; this is the only time they're shown.\n" +
        $"**Sign-in name:** `{signInName}`\n**Temporary password:** `{temporaryPassword}`\n**Sign in:** {SignInUrl}";
}
