namespace RngHelpdesk.Api.Discord;

/// <param name="OwnerOnly">Only Owner and Site Administrator may run it, judged by their role on the site.</param>
public sealed record DiscordCommand(string Name, string Description, bool OwnerOnly = false);

public static class DiscordCommands
{
    public const string WhoAmI = "whoami";
    public const string Apply = "apply";
    public const string Export = "export";

    public static IReadOnlyList<DiscordCommand> All { get; } =
    [
        new(WhoAmI, "Show your linked RuneScape accounts, rank, points and role"),
        new(Apply, "Apply to join the clan"),
        new(Export, "DM yourself a CSV of every member, their ranks and points", OwnerOnly: true)
    ];
}
