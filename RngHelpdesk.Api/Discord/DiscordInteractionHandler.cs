using System.Text.Json;
using System.Text.Json.Nodes;
using RngHelpdesk.Api.Discord.Applications;
using RngHelpdesk.Api.Discord.PointRequests;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Api.Discord;

/// <summary>Turns a verified Discord interaction into its response. Discord allows 3 seconds, so everything here reads from memory.</summary>
public sealed class DiscordInteractionHandler(
    IUserSummaryReadStore users,
    IReadOnlyList<DiscordCommand> commands,
    IExportCommandRunner? exports = null,
    DiscordApplicationFlow? applications = null,
    DiscordPointRequestFlow? pointRequests = null)
{
    private const int Ping = 1;
    private const int ApplicationCommand = 2;
    private const int MessageComponent = 3;
    private const int ModalSubmit = 5;
    private const int Pong = 1;
    private const int ChannelMessage = 4;
    private const int DeferredChannelMessage = 5;
    private const int EphemeralFlag = 64;

    /// <summary>Null when the body is not an interaction this endpoint understands.</summary>
    public async Task<JsonObject?> HandleAsync(string body, CancellationToken ct)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(body); }
        catch (JsonException) { return null; }

        if (root is not JsonObject interaction || interaction["type"] is not JsonValue typeNode || !typeNode.TryGetValue<int>(out var type))
            return null;

        if (type == Ping)
            return new JsonObject { ["type"] = Pong };

        if (type is not (ApplicationCommand or MessageComponent or ModalSubmit))
            return null;

        // In a server the caller is under "member"; in a DM, directly under "user".
        var callerId = (interaction["member"]?["user"]?["id"] ?? interaction["user"]?["id"])?.GetValue<string>();
        if (!ulong.TryParse(callerId, out var discordId))
            return Reply("I couldn't tell who you are.");

        // Applications are the one flow open to people who aren't members yet.
        if (type == ModalSubmit && interaction["data"]?["custom_id"]?.GetValue<string>() == DiscordApplicationFlow.ModalId)
            return applications is null ? Reply("Applications aren't available right now.") : applications.Submit(interaction, discordId);

        // Point requests need an active member; the modal can only be opened by a staff member (checked in the flow).
        if (type == ModalSubmit && DiscordPointRequestFlow.IsPointRequestModal(interaction["data"]?["custom_id"]?.GetValue<string>()))
            return pointRequests is null
                ? Reply("Point requests aren't available right now.")
                : await pointRequests.SubmitDecisionAsync(interaction, interaction["data"]!["custom_id"]!.GetValue<string>(), discordId, ct);

        if (type == MessageComponent)
        {
            var customId = interaction["data"]?["custom_id"]?.GetValue<string>();
            if (DiscordPointRequestFlow.IsPointRequestComponent(customId))
                return pointRequests is null ? Reply("Point requests aren't available right now.") : await pointRequests.PressAsync(customId!, discordId, ct);
            return applications is not null && DiscordApplicationFlow.IsApplicationComponent(customId)
                ? await applications.PressAsync(interaction, customId!, discordId, ct)
                : Reply("I don't know that button.");
        }

        if (type != ApplicationCommand)
            return null;

        var name = interaction["data"]?["name"]?.GetValue<string>();
        var command = commands.FirstOrDefault(c => c.Name == name);
        if (command is null)
            return Reply("I don't know that command.");

        if (command.Name == DiscordCommands.Apply)
            return applications is null ? Reply("Applications aren't available right now.") : await applications.StartAsync(discordId, ct);

        var member = await users.GetByIdAsync(discordId, ct);
        if (member is null || !member.IsActive)
            return Reply("You aren't a linked, active member of the clan site, so I can't do that for you.");

        if (command.OwnerOnly && !member.AppRole.HasOwnerAccess())
            return Reply("Only the clan owner can use that command.");

        if (command.Name == DiscordCommands.Export && exports is not null)
        {
            // Building and DMing the file can outlast Discord's 3 seconds, so acknowledge now and edit the reply when done.
            exports.Start(discordId, interaction["token"]?.GetValue<string>() ?? "");
            return new JsonObject { ["type"] = DeferredChannelMessage, ["data"] = new JsonObject { ["flags"] = EphemeralFlag } };
        }

        if (command.Name == DiscordCommands.RequestPoints)
            return pointRequests is null ? Reply("Point requests aren't available right now.") : pointRequests.Start(interaction, discordId);

        return command.Name == DiscordCommands.WhoAmI ? Reply(WhoAmI(member)) : Reply("I don't know that command.");
    }

    private static string WhoAmI(UserSummaryReadModel member)
    {
        // The Site Administrator's role shows as Administrator, except to another Site Administrator.
        var role = member.AppRole.VisibleTo(member.AppRole);
        var rsns = member.RunescapeAccounts.Count == 0
            ? "none linked"
            : string.Join(", ", member.RunescapeAccounts.Select(a => a.Username));

        return $"**RuneScape accounts:** {rsns}\n**Rank:** {member.Rank.Name}\n**Points:** {member.ClanPoints:N0}\n**Role:** {role}";
    }

    internal static JsonObject Reply(string content) => new()
    {
        ["type"] = ChannelMessage,
        ["data"] = new JsonObject { ["content"] = content, ["flags"] = EphemeralFlag }
    };
}
