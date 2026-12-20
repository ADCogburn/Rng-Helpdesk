namespace RngHelpdesk.Api.Discord;

/// <param name="Type">Discord option type: 3 string, 11 attachment.</param>
public sealed record DiscordCommandOption(string Name, string Description, int Type, bool Required = true, int? MaxLength = null);

/// <param name="OwnerOnly">Only Owner and Site Administrator may run it, judged by their role on the site.</param>
public sealed record DiscordCommand(string Name, string Description, bool OwnerOnly = false, IReadOnlyList<DiscordCommandOption>? Options = null);

public static class DiscordCommands
{
    public const string WhoAmI = "whoami";
    public const string Apply = "apply";
    public const string Export = "export";
    public const string RequestPoints = "request-points";

    public static IReadOnlyList<DiscordCommand> All { get; } =
    [
        new(WhoAmI, "Show your linked RuneScape accounts, rank, points and role"),
        new(Apply, "Apply to join the clan"),
        new(Export, "DM yourself a CSV of every member, their ranks and points", OwnerOnly: true),
        new(RequestPoints, "Ask staff for clan points for something the site doesn't count", Options:
        [
            new("description", "What you did, e.g. taught a learner a raid", 3, MaxLength: 500),
            new("screenshot", "A screenshot as proof", 11)
        ])
    ];
}
