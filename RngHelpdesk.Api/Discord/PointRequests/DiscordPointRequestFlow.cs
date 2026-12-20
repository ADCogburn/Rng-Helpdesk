using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using RngHelpdesk.Api.Discord.Applications;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Points.Commands;
using RngHelpdesk.Contracts.PointRequests;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Discord.PointRequests;

/// <summary>
/// The /request-points flow: a member submits a description and a screenshot, staff approve (with an amount) or decline
/// (with a reason) from buttons on a review message, and the member gets a DM either way.
/// Slow work (the image download, Discord REST, the database) runs after a deferred answer, because Discord allows 3 seconds.
/// </summary>
public sealed class DiscordPointRequestFlow(
    IPointRequestStore store,
    IUserSummaryReadStore users,
    IDiscordApi api,
    ICommandHandler<AddPointsToUserRequest> addPoints,
    IDiscordBackground background,
    IOptions<DiscordOptions> options,
    ILogger<DiscordPointRequestFlow> logger)
{
    public const int MaxPending = 3;
    public const int DefaultPoints = 2;
    public const int MaxDescriptionLength = 500;
    public const int MaxDeclineReasonLength = 500;

    private const string ApprovePrefix = "points:approve:";
    private const string DeclinePrefix = "points:decline:";
    private const string ApproveModalPrefix = "points:approve-modal:";
    private const string DeclineModalPrefix = "points:decline-modal:";

    private const int ChannelMessage = 4;
    private const int DeferredChannelMessage = 5;
    private const int DeferredUpdateMessage = 6;
    private const int ModalResponse = 9;
    private const int EphemeralFlag = 64;

    public static bool IsPointRequestComponent(string? customId) =>
        customId is not null && (customId.StartsWith(ApprovePrefix) || customId.StartsWith(DeclinePrefix));

    public static bool IsPointRequestModal(string? customId) =>
        customId is not null && (customId.StartsWith(ApproveModalPrefix) || customId.StartsWith(DeclineModalPrefix));

    // ---- /request-points ----

    /// <summary>Called for an active member; everything slow happens in the background.</summary>
    public JsonObject Start(JsonObject interaction, ulong callerId)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ReviewChannelId))
            return DiscordInteractionHandler.Reply("Point requests aren't open right now. Please ask an admin.");

        var data = interaction["data"];
        var description = StringOption(data, "description")?.Trim() ?? "";
        var attachmentId = StringOption(data, "screenshot");
        var attachment = attachmentId is null ? null : data?["resolved"]?["attachments"]?[attachmentId];
        var url = attachment?["url"]?.GetValue<string>();

        if (description.Length == 0 || url is null)
            return DiscordInteractionHandler.Reply("Please give a description and attach a screenshot as proof.");
        if (description.Length > MaxDescriptionLength)
            return DiscordInteractionHandler.Reply($"Please keep the description under {MaxDescriptionLength} characters.");

        var token = interaction["token"]?.GetValue<string>() ?? "";
        var username = (interaction["member"]?["user"] ?? interaction["user"])?["username"]?.GetValue<string>() ?? "";

        background.Run((sp, ct) =>
            sp.GetRequiredService<DiscordPointRequestFlow>().ProcessSubmissionAsync(callerId, username, description, url, token, ct));

        return new JsonObject { ["type"] = DeferredChannelMessage, ["data"] = new JsonObject { ["flags"] = EphemeralFlag } };
    }

    private static string? StringOption(JsonNode? data, string name) =>
        data?["options"]?.AsArray().FirstOrDefault(o => o?["name"]?.GetValue<string>() == name)?["value"]?.ToString();

    public async Task ProcessSubmissionAsync(
        ulong discordId, string username, string description, string imageUrl, string token, CancellationToken ct)
    {
        var member = await users.GetByIdAsync(discordId, ct);
        if (member is null || !member.IsActive)
        {
            await Edit(token, "You aren't a linked, active member of the clan site, so I can't do that for you.", ct);
            return;
        }

        if (await store.CountPendingAsync(discordId, ct) >= MaxPending)
        {
            await Edit(token, $"You already have {MaxPending} requests waiting for review. Wait for one to be decided, then try again.", ct);
            return;
        }

        var image = await api.DownloadImageAsync(imageUrl, ct);
        if (image is null)
        {
            await Edit(token, "I couldn't use that screenshot. Attach an image (PNG, JPG, GIF or WebP) under 8 MB and try again.", ct);
            return;
        }

        var request = await store.AddPendingAsync(new NewPointRequest(discordId, username, description), ct);

        try
        {
            var fileName = "proof" + ExtensionFor(image.ContentType);
            var posted = await api.PostChannelMessageWithFileAsync(
                options.Value.ReviewChannelId, ReviewMessage(request, member, fileName), fileName, image.Bytes, image.ContentType, ct);
            await store.AttachReviewAsync(request.Id, posted.Id, posted.FirstAttachmentUrl, ct);
            logger.LogInformation("Point request {Id} from {DiscordId} posted for review as message {MessageId}.", request.Id, discordId, posted.Id);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "Could not post point request {Id} for review.", request.Id);
            await store.DeletePendingAsync(request.Id, ct);
            await Edit(token, "Something went wrong sending your request to the admins. Please try again in a few minutes.", ct);
            return;
        }

        await Edit(token, "Thanks! Your request is with the admins. You'll get a DM from me when it's decided.", ct);
    }

    private static string ExtensionFor(string contentType) => contentType.ToLowerInvariant() switch
    {
        "image/png" => ".png",
        "image/gif" => ".gif",
        "image/webp" => ".webp",
        _ => ".jpg"
    };

    private static JsonObject ReviewMessage(PointRequest request, UserSummaryReadModel member, string fileName)
    {
        var rsns = member.RunescapeAccounts.Count == 0 ? "none linked" : string.Join(", ", member.RunescapeAccounts.Select(a => a.Username));
        return new JsonObject
        {
            ["embeds"] = new JsonArray(new JsonObject
            {
                ["title"] = "Point request",
                ["description"] = $"<@{request.DiscordId}> ({request.DiscordUsername})",
                ["color"] = 0xC9A24B,
                ["fields"] = new JsonArray(
                    Field("What they did", request.Description),
                    Field("RuneScape accounts", rsns),
                    Field("Rank", $"{member.Rank.Name} · {member.ClanPoints:N0} points")),
                ["image"] = new JsonObject { ["url"] = "attachment://" + fileName }
            }),
            ["components"] = new JsonArray(new JsonObject
            {
                ["type"] = 1,
                ["components"] = new JsonArray(
                    new JsonObject { ["type"] = 2, ["style"] = 3, ["label"] = "Approve", ["custom_id"] = ApprovePrefix + request.Id },
                    new JsonObject { ["type"] = 2, ["style"] = 4, ["label"] = "Decline", ["custom_id"] = DeclinePrefix + request.Id })
            }),
            ["attachments"] = new JsonArray(new JsonObject { ["id"] = 0, ["filename"] = fileName }),
            // Never ping anyone from the review post.
            ["allowed_mentions"] = new JsonObject { ["parse"] = new JsonArray() }
        };
    }

    private static JsonObject Field(string name, string value) =>
        new() { ["name"] = name, ["value"] = value.Length > 1000 ? value[..1000] : value };

    // ---- Approve / Decline pressed: open the modal ----

    public async Task<JsonObject> PressAsync(string customId, ulong callerId, CancellationToken ct)
    {
        var approve = customId.StartsWith(ApprovePrefix);
        var idText = customId[(approve ? ApprovePrefix : DeclinePrefix).Length..];
        if (!long.TryParse(idText, out var id))
            return DiscordInteractionHandler.Reply("I don't recognise that request.");

        var refusal = await CheckReviewerAsync(callerId, id, ct);
        if (refusal is not null) return refusal;

        return approve
            ? Modal(ApproveModalPrefix + id, "Approve point request", "Points to award", DefaultPoints.ToString(), "points", paragraph: false)
            : Modal(DeclineModalPrefix + id, "Decline point request", "Reason (sent to the member)", null, "reason", paragraph: true);
    }

    private static JsonObject Modal(string customId, string title, string label, string? value, string inputId, bool paragraph)
    {
        var input = new JsonObject
        {
            ["type"] = 4,
            ["custom_id"] = inputId,
            ["label"] = label,
            ["style"] = paragraph ? 2 : 1,
            ["required"] = true,
            ["max_length"] = paragraph ? MaxDeclineReasonLength : 6
        };
        if (value is not null) input["value"] = value;

        return new JsonObject
        {
            ["type"] = ModalResponse,
            ["data"] = new JsonObject
            {
                ["custom_id"] = customId,
                ["title"] = title,
                ["components"] = new JsonArray(new JsonObject { ["type"] = 1, ["components"] = new JsonArray(input) })
            }
        };
    }

    /// <summary>The review channel is admin-only in Discord, but a decision is trusted only from an active member with a staff role.</summary>
    private async Task<JsonObject?> CheckReviewerAsync(ulong callerId, long id, CancellationToken ct)
    {
        var presser = await users.GetByIdAsync(callerId, ct);
        if (presser is null || !presser.IsActive || !presser.AppRole.IsStaff())
            return DiscordInteractionHandler.Reply("Only clan admins can review point requests.");

        var request = await store.GetAsync(id, ct);
        if (request is null)
            return DiscordInteractionHandler.Reply("I can't find that request.");
        if (request.Status != PointRequestStatus.Pending)
            return DiscordInteractionHandler.Reply($"That request was already {request.Status.ToString().ToLowerInvariant()}.");
        return null;
    }

    // ---- modal submitted ----

    public async Task<JsonObject> SubmitDecisionAsync(JsonObject interaction, string customId, ulong callerId, CancellationToken ct)
    {
        var approve = customId.StartsWith(ApproveModalPrefix);
        var idText = customId[(approve ? ApproveModalPrefix : DeclineModalPrefix).Length..];
        if (!long.TryParse(idText, out var id))
            return DiscordInteractionHandler.Reply("I don't recognise that request.");

        var refusal = await CheckReviewerAsync(callerId, id, ct);
        if (refusal is not null) return refusal;

        var answers = DiscordApplicationFlow.ReadAnswers(interaction["data"]);
        int? points = null;
        string? reason = null;
        if (approve)
        {
            var text = answers.GetValueOrDefault("points")?.FirstOrDefault()?.Trim();
            if (!int.TryParse(text, out var parsed) || parsed <= 0)
                return DiscordInteractionHandler.Reply("Enter a whole number of points above zero, then press Approve again.");
            points = parsed;
        }
        else
        {
            reason = answers.GetValueOrDefault("reason")?.FirstOrDefault()?.Trim();
            if (string.IsNullOrEmpty(reason))
                return DiscordInteractionHandler.Reply("A reason is required to decline. Press Decline again.");
        }

        var request = (await store.GetAsync(id, ct))!;
        var token = interaction["token"]?.GetValue<string>() ?? "";
        var embeds = interaction["message"]?["embeds"]?.DeepClone() as JsonArray ?? [];
        var reviewer = (interaction["member"]?["user"] ?? interaction["user"])?["username"]?.GetValue<string>() ?? "an admin";

        background.Run((sp, ct2) =>
            sp.GetRequiredService<DiscordPointRequestFlow>().DecideAsync(request, approve, points, reason, callerId, reviewer, token, embeds, ct2));

        return new JsonObject { ["type"] = DeferredUpdateMessage };
    }

    public async Task DecideAsync(
        PointRequest request, bool approve, int? points, string? reason, ulong reviewerId, string reviewerName,
        string token, JsonArray embeds, CancellationToken ct)
    {
        var status = approve ? PointRequestStatus.Approved : PointRequestStatus.Declined;

        // Claiming the decision first is what makes the points apply exactly once.
        if (!await store.TryDecideAsync(request.Id, status, points, reason, reviewerId, ct))
        {
            await api.FollowUpAsync(token, "Someone else already decided that request.", ct);
            return;
        }

        if (approve)
        {
            var summary = request.Description.Length > 100 ? request.Description[..100] + "…" : request.Description;
            var result = await addPoints.Handle(new AddPointsToUserRequest
            {
                ActingUserId = reviewerId,
                UserId = request.DiscordId,
                Points = points!.Value,
                Reason = $"Point request #{request.Id}: {summary}"
            }, ct);

            if (!result.Success)
            {
                logger.LogWarning("Applying points for request {Id} failed: {Error}", request.Id, result.Error);
                await store.ReopenAsync(request.Id, ct);
                await api.FollowUpAsync(token, $"I couldn't add the points: {result.Error} The request is still pending.", ct);
                return;
            }
        }

        // An approval's DM comes from the shared points notifier inside AddPointsToUserHandler; only a decline is sent here.
        var dmSent = true;
        if (!approve)
        {
            dmSent = await api.TrySendDirectMessageAsync(
                request.DiscordId, $"Your point request wasn't approved this time.\nReason: {reason}", ct);
            logger.LogInformation("Point request {Id} {Status}; DM {Outcome}.", request.Id, status, dmSent ? "sent" : "failed");
        }

        var line = approve ? $"Approved ({points:N0} points) by {reviewerName}" : $"Declined by {reviewerName}: {reason}";
        if (!dmSent) line += " (couldn't DM the member: their DMs may be closed)";
        embeds.Add(new JsonObject { ["description"] = line, ["color"] = approve ? 0x2ECC71 : 0xE74C3C });

        await api.EditOriginalResponseAsync(token, new JsonObject { ["embeds"] = embeds, ["components"] = new JsonArray() }, ct);
    }

    private Task Edit(string token, string content, CancellationToken ct) =>
        api.EditOriginalResponseAsync(token, new JsonObject { ["content"] = content }, ct);
}
