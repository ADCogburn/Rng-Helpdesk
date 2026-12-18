using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using RngHelpdesk.Contracts.Applications;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Models.Users.Dtos;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Users.Commands;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Discord.Applications;

/// <summary>
/// The /apply flow: a modal, a staff review message with Approve and Decline buttons, and a DM with the result.
/// Anything slow (hiscores, Discord REST, the database) runs after a deferred answer, because Discord allows 3 seconds.
/// </summary>
public sealed class DiscordApplicationFlow(
    IApplicationStore store,
    IUserSummaryReadStore users,
    IUserLookupReadStore lookup,
    IHiscoresClient hiscores,
    IDiscordApi api,
    ICommandHandler<CreateUserRequest, CreateUserResponse> createUser,
    IDiscordBackground background,
    IOptions<DiscordOptions> options,
    ILogger<DiscordApplicationFlow> logger)
{
    public const string ModalId = "apply:modal";
    private const string ApprovePrefix = "apply:approve:";
    private const string DeclinePrefix = "apply:decline:";

    private const int ModalResponse = 9;
    private const int DeferredChannelMessage = 5;
    private const int DeferredUpdateMessage = 6;
    private const int EphemeralFlag = 64;

    public static readonly IReadOnlyList<(string Value, string Label)> InterestOptions =
    [
        ("pvm", "PvM / bossing"),
        ("raids", "Raids"),
        ("skilling", "Skilling"),
        ("pvp", "PvP"),
        ("social", "Chilling and chatting")
    ];

    public static bool IsApplicationComponent(string? customId) =>
        customId is not null && (customId.StartsWith(ApprovePrefix) || customId.StartsWith(DeclinePrefix));

    // ---- /apply ----

    public async Task<JsonObject> StartAsync(ulong callerId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ReviewChannelId))
            return DiscordInteractionHandler.Reply("Applications aren't open right now. Please ask an admin.");

        if (await lookup.ExistsWithDiscordIdAsync(callerId, ct))
            return DiscordInteractionHandler.Reply("You're already a member of the clan site, so there's nothing to apply for.");

        if (await store.HasPendingAsync(callerId, ct))
            return DiscordInteractionHandler.Reply("You already have an application waiting for review. You'll get a DM when it's decided.");

        return Modal();
    }

    private static JsonObject Modal() => new()
    {
        ["type"] = ModalResponse,
        ["data"] = new JsonObject
        {
            ["custom_id"] = ModalId,
            ["title"] = "Apply to join RNG",
            ["components"] = new JsonArray(
                Label("Your RuneScape names", "One per line, up to 10.",
                    new JsonObject { ["type"] = 4, ["custom_id"] = "rsns", ["style"] = 2, ["required"] = true, ["max_length"] = 200 }),
                Label("Favorite boss", null,
                    new JsonObject { ["type"] = 4, ["custom_id"] = "boss", ["style"] = 1, ["required"] = true, ["max_length"] = 100 }),
                Label("What are you into?", "Pick as many as you like.",
                    new JsonObject
                    {
                        ["type"] = 3, ["custom_id"] = "interests", ["required"] = true, ["min_values"] = 1,
                        ["max_values"] = InterestOptions.Count,
                        ["options"] = new JsonArray(InterestOptions
                            .Select(o => (JsonNode)new JsonObject { ["label"] = o.Label, ["value"] = o.Value }).ToArray())
                    }),
                Label("How did you find us?", null,
                    new JsonObject { ["type"] = 4, ["custom_id"] = "found", ["style"] = 1, ["required"] = true, ["max_length"] = 200 }))
        }
    };

    private static JsonObject Label(string label, string? description, JsonObject component)
    {
        var node = new JsonObject { ["type"] = 18, ["label"] = label, ["component"] = component };
        if (description is not null) node["description"] = description;
        return node;
    }

    // ---- modal submitted ----

    public JsonObject Submit(JsonObject interaction, ulong callerId)
    {
        var answers = ReadAnswers(interaction["data"]);
        var token = interaction["token"]?.GetValue<string>() ?? "";
        var username = (interaction["member"]?["user"] ?? interaction["user"])?["username"]?.GetValue<string>() ?? "";

        background.Run((sp, ct) =>
            sp.GetRequiredService<DiscordApplicationFlow>().ProcessSubmissionAsync(callerId, username, answers, token, ct));

        return new JsonObject { ["type"] = DeferredChannelMessage, ["data"] = new JsonObject { ["flags"] = EphemeralFlag } };
    }

    /// <summary>Every answered component, by custom id: text inputs give their value, selects their chosen values.</summary>
    internal static Dictionary<string, string[]> ReadAnswers(JsonNode? node)
    {
        var answers = new Dictionary<string, string[]>();
        void Walk(JsonNode? n)
        {
            switch (n)
            {
                case JsonArray array:
                    foreach (var item in array) Walk(item);
                    break;
                case JsonObject obj:
                    if (obj["custom_id"] is JsonValue id && id.TryGetValue<string>(out var key))
                    {
                        if (obj["values"] is JsonArray values)
                            answers[key] = values.Select(v => v?.GetValue<string>() ?? "").ToArray();
                        else if (obj["value"] is JsonValue value && value.TryGetValue<string>(out var text))
                            answers[key] = [text];
                    }
                    Walk(obj["components"]);
                    Walk(obj["component"]);
                    break;
            }
        }
        Walk(node?["components"]);
        return answers;
    }

    public async Task ProcessSubmissionAsync(
        ulong discordId, string username, Dictionary<string, string[]> answers, string token, CancellationToken ct)
    {
        var problems = new List<string>();
        var rsns = ApplicationRsns.Parse(answers.GetValueOrDefault("rsns")?.FirstOrDefault());
        var boss = answers.GetValueOrDefault("boss")?.FirstOrDefault()?.Trim() ?? "";
        var found = answers.GetValueOrDefault("found")?.FirstOrDefault()?.Trim() ?? "";
        var interests = (answers.GetValueOrDefault("interests") ?? [])
            .Select(v => InterestOptions.FirstOrDefault(o => o.Value == v).Label)
            .Where(l => l is not null).ToList();

        if (await lookup.ExistsWithDiscordIdAsync(discordId, ct))
        {
            await Edit(token, "You're already a member of the clan site, so there's nothing to apply for.", ct);
            return;
        }

        if (rsns.Count == 0) problems.Add("Enter at least one RuneScape name.");
        if (rsns.Count > ApplicationRsns.MaxCount) problems.Add($"Enter at most {ApplicationRsns.MaxCount} names.");
        if (string.IsNullOrWhiteSpace(boss) || string.IsNullOrWhiteSpace(found) || interests.Count == 0)
            problems.Add("Fill in every question.");

        var stats = new Dictionary<string, HiscoreLookup>();
        if (rsns.Count is > 0 and <= ApplicationRsns.MaxCount)
        {
            var checks = await Task.WhenAll(rsns.Select(async rsn => (rsn, result: await CheckRsnAsync(rsn, ct))));
            foreach (var (rsn, result) in checks)
            {
                if (result.Problem is not null) problems.Add(result.Problem);
                else stats[rsn] = result.Stats!;
            }
        }

        if (problems.Count > 0)
        {
            await Edit(token, "I couldn't take that application:\n" + string.Join('\n', problems.Select(p => "• " + p))
                + "\n\nRun `/apply` again once that's fixed.", ct);
            return;
        }

        var application = await store.AddPendingAsync(new NewApplication(discordId, username, rsns, boss, interests, found), ct);
        if (application is null)
        {
            await Edit(token, "You already have an application waiting for review. You'll get a DM when it's decided.", ct);
            return;
        }

        try
        {
            var messageId = await api.PostChannelMessageAsync(options.Value.ReviewChannelId, ReviewMessage(application, stats), ct);
            logger.LogInformation("Application {Id} from {DiscordId} posted for review as message {MessageId}.", application.Id, discordId, messageId);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "Could not post application {Id} for review.", application.Id);
            await store.DeletePendingAsync(application.Id, ct);
            await Edit(token, "Something went wrong sending your application to the admins. Please try `/apply` again in a few minutes.", ct);
            return;
        }

        await Edit(token, "Thanks! Your application is with the admins. You'll get a DM from me when it's decided.", ct);
    }

    private async Task<(string? Problem, HiscoreLookup? Stats)> CheckRsnAsync(string rsn, CancellationToken ct)
    {
        if (!ApplicationRsns.IsValidFormat(rsn))
            return ($"“{rsn}” isn't a valid RuneScape name (1 to 12 letters, numbers, spaces, hyphens or underscores).", null);

        if (await lookup.ExistsWithRunescapeUsernameAsync(rsn, ct))
            return ($"“{rsn}” is already linked to a member.", null);

        var result = await hiscores.LookupAsync(rsn, ct);
        return result.Status switch
        {
            HiscoreStatus.Found => (null, result),
            HiscoreStatus.NotFound => ($"“{rsn}” isn't on the Old School hiscores. Check the spelling, and that the account has been ranked.", null),
            _ => ($"I couldn't reach the hiscores to check “{rsn}”. Try again in a few minutes.", null)
        };
    }

    private static JsonObject ReviewMessage(ClanApplication application, Dictionary<string, HiscoreLookup> stats)
    {
        var rsnLines = application.Rsns.Select(r => stats.TryGetValue(r, out var s)
            ? $"**{r}** · total level {s.TotalLevel:N0} · {s.TotalXp:N0} xp"
            : $"**{r}**");

        return new JsonObject
        {
            ["embeds"] = new JsonArray(new JsonObject
            {
                ["title"] = "New clan application",
                ["description"] = $"<@{application.DiscordId}> ({application.DiscordUsername})",
                ["color"] = 0xC9A24B,
                ["fields"] = new JsonArray(
                    Field("RuneScape accounts", string.Join('\n', rsnLines)),
                    Field("Favorite boss", application.FavoriteBoss),
                    Field("Interests", string.Join(", ", application.Interests)),
                    Field("How they found us", application.HowFound))
            }),
            ["components"] = new JsonArray(new JsonObject
            {
                ["type"] = 1,
                ["components"] = new JsonArray(
                    new JsonObject { ["type"] = 2, ["style"] = 3, ["label"] = "Approve", ["custom_id"] = ApprovePrefix + application.Id },
                    new JsonObject { ["type"] = 2, ["style"] = 4, ["label"] = "Decline", ["custom_id"] = DeclinePrefix + application.Id })
            }),
            // Never ping anyone from the review post.
            ["allowed_mentions"] = new JsonObject { ["parse"] = new JsonArray() }
        };
    }

    private static JsonObject Field(string name, string value) =>
        new() { ["name"] = name, ["value"] = value.Length > 1000 ? value[..1000] : value };

    // ---- Approve / Decline pressed ----

    public async Task<JsonObject> PressAsync(JsonObject interaction, string customId, ulong callerId, CancellationToken ct)
    {
        var approve = customId.StartsWith(ApprovePrefix);
        var idText = customId[(approve ? ApprovePrefix : DeclinePrefix).Length..];
        if (!long.TryParse(idText, out var id))
            return DiscordInteractionHandler.Reply("I don't recognise that application.");

        // The review channel is admin-only in Discord, but the button is only trusted for members who hold a staff role.
        var presser = await users.GetByIdAsync(callerId, ct);
        if (presser is null || !presser.IsActive || !presser.AppRole.IsStaff())
            return DiscordInteractionHandler.Reply("Only clan admins can review applications.");

        var application = await store.GetAsync(id, ct);
        if (application is null)
            return DiscordInteractionHandler.Reply("I can't find that application.");
        if (application.Status != ApplicationStatus.Pending)
            return DiscordInteractionHandler.Reply($"That application was already {application.Status.ToString().ToLowerInvariant()}.");

        var token = interaction["token"]?.GetValue<string>() ?? "";
        var embeds = interaction["message"]?["embeds"]?.DeepClone() as JsonArray ?? [];
        var reviewer = (interaction["member"]?["user"] ?? interaction["user"])?["username"]?.GetValue<string>() ?? "an admin";

        background.Run((sp, token2) =>
            sp.GetRequiredService<DiscordApplicationFlow>().DecideAsync(application, approve, callerId, reviewer, token, embeds, token2));

        return new JsonObject { ["type"] = DeferredUpdateMessage };
    }

    public async Task DecideAsync(
        ClanApplication application, bool approve, ulong reviewerId, string reviewerName, string token, JsonArray embeds, CancellationToken ct)
    {
        if (approve)
        {
            string? conflict = null;
            if (await lookup.ExistsWithDiscordIdAsync(application.DiscordId, ct))
                conflict = "They're already a member.";
            else
                foreach (var rsn in application.Rsns)
                    if (await lookup.ExistsWithRunescapeUsernameAsync(rsn, ct))
                    {
                        conflict = $"“{rsn}” has been linked to a member since they applied.";
                        break;
                    }

            if (conflict is not null)
            {
                await api.FollowUpAsync(token, $"I couldn't approve this: {conflict} Decline it or sort the accounts out first.", ct);
                return;
            }

            var created = await createUser.Handle(new CreateUserRequest
            {
                ActingUserId = reviewerId,
                DiscordAccount = new DiscordAccountDto { DiscordId = application.DiscordId, Username = application.DiscordUsername },
                RunescapeAccounts = application.Rsns.Select(r => new RunescapeAccountDto { Username = r }).ToList()
            }, ct);

            if (!created.Success)
            {
                logger.LogWarning("Approving application {Id} failed: {Error}", application.Id, created.Error);
                await api.FollowUpAsync(token, $"I couldn't create the member: {created.Error}", ct);
                return;
            }
        }

        var status = approve ? ApplicationStatus.Approved : ApplicationStatus.Declined;
        if (!await store.TryDecideAsync(application.Id, status, reviewerId, ct))
            logger.LogWarning("Application {Id} was decided by someone else at the same time.", application.Id);

        var dmText = approve
            ? "Good news! Your application to join RNG has been **approved**. Welcome to the clan! An admin will be in touch about signing in to the site."
            : "Thanks for applying to RNG. Unfortunately your application wasn't accepted this time. Feel free to ask an admin if you have questions.";
        var dmSent = await api.TrySendDirectMessageAsync(application.DiscordId, dmText, ct);

        var summary = $"{(approve ? "Approved" : "Declined")} by {reviewerName}" + (dmSent ? "" : " (couldn't DM the applicant: their DMs may be closed)");
        embeds.Add(new JsonObject { ["description"] = summary, ["color"] = approve ? 0x2ECC71 : 0xE74C3C });

        await api.EditOriginalResponseAsync(token, new JsonObject { ["embeds"] = embeds, ["components"] = new JsonArray() }, ct);
    }

    private Task Edit(string token, string content, CancellationToken ct) =>
        api.EditOriginalResponseAsync(token, new JsonObject { ["content"] = content }, ct);
}
