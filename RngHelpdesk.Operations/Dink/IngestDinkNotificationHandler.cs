using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

/// <summary>
/// Validates one Dink notification and relays it to Discord. Checks run in order: URL token, payload,
/// RSN linked to an active member, rate limit, account hash. A type resolves to its own webhook, else Primary; a type switched off, or with neither, is dropped. Every request is logged; a rejected one
/// never reaches Discord.
/// </summary>
public sealed class IngestDinkNotificationHandler(
    IDinkTokenStore tokens,
    IDinkAccountBindingStore bindings,
    IDinkRoutingStore routing,
    IDinkRequestLog log,
    IDiscordWebhookClient discord,
    IUserSummaryReadStore users,
    DinkRsnRateLimiter rateLimiter,
    TimeProvider clock,
    IReadOnlyList<TimeSpan>? retryDelays = null,
    IBigDropRecorder? bigDrops = null,
    DinkRelayDeduplicator? deduplicator = null)
    : ICommandHandler<IngestDinkNotificationCommand, IngestDinkNotificationResponse>
{
    /// <summary>Waits before each retry after the first attempt, so a failed relay is tried 3 times.</summary>
    public static readonly IReadOnlyList<TimeSpan> DefaultRetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)];

    private readonly IReadOnlyList<TimeSpan> _retryDelays = retryDelays ?? DefaultRetryDelays;

    public async Task<CommandResult<IngestDinkNotificationResponse>> Handle(
        IngestDinkNotificationCommand command, CancellationToken cancellationToken = default)
    {
        string? type = null, rsn = null, hash = null;
        string? storedPayload = null;
        string? discordOutcome = null;
        var outcome = DinkIngestOutcome.InvalidToken;
        var reason = "";

        try
        {
            if (!await TokenMatchesAsync(command.Token, cancellationToken))
            {
                (outcome, reason) = (DinkIngestOutcome.InvalidToken, "Invalid token.");
            }
            else if (!TryParsePayload(command.PayloadJson, out type, out rsn, out hash))
            {
                (outcome, reason) = (DinkIngestOutcome.InvalidPayload, "Payload is not JSON with type, playerName and dinkAccountHash.");
            }
            else if (DinkTypes.IsDiscarded(type))
            {
                // Metadata noise (logins and the like): thrown away with no log row, no rate-limit or hash bookkeeping.
                return CommandResult<IngestDinkNotificationResponse>.Ok(new IngestDinkNotificationResponse(DinkIngestOutcome.Dropped));
            }
            else
            {
                (outcome, reason, discordOutcome) = await ProcessAsync(command, type!, rsn!, hash!, cancellationToken);
            }

            storedPayload = IsJson(command.PayloadJson) ? command.PayloadJson : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            CommandHandler.OnUnexpectedException?.Invoke(ex);
            outcome = DinkIngestOutcome.RelayFailed;
            reason = "Unexpected error while handling the request.";
        }

        var accepted = outcome is DinkIngestOutcome.Relayed or DinkIngestOutcome.Dropped;

        await AppendLogAsync(new DinkRequestLogEntry(
            clock.GetUtcNow(), type, rsn, hash, accepted, outcome.ToString(), reason, discordOutcome, storedPayload));

        return CommandResult<IngestDinkNotificationResponse>.Ok(new IngestDinkNotificationResponse(outcome));
    }

    private async Task<(DinkIngestOutcome Outcome, string Reason, string? DiscordOutcome)> ProcessAsync(
        IngestDinkNotificationCommand command, string type, string rsn, string hash, CancellationToken ct)
    {
        var user = await users.GetByRunescapeUsernameAsync(rsn, ct);

        if (user is null)
            return (DinkIngestOutcome.UnknownPlayer, "RSN is not linked to a member.", null);

        if (!user.IsActive)
            return (DinkIngestOutcome.InactiveMember, "Member is deactivated.", null);

        if (!rateLimiter.TryAcquire(rsn))
            return (DinkIngestOutcome.RateLimited, "Rate limit exceeded for this RSN.", null);

        var bound = await bindings.BindIfUnseenAsync(rsn, hash, ct);

        if (!string.Equals(bound, hash, StringComparison.Ordinal))
            return (DinkIngestOutcome.HashMismatch, "dinkAccountHash does not match the one bound to this RSN.", null);

        var table = await routing.GetAsync(ct);

        if (DinkTypes.Find(type) is not { } known)
            return (DinkIngestOutcome.Dropped, "Unknown type, so it is dropped.", "dropped");

        if (table.Resolve(known.Key) is not { } webhook)
        {
            await RecordBigDropsAsync(type, rsn, command.PayloadJson, ct);
            return (DinkIngestOutcome.Dropped, "Type is switched off or has no webhook (own or Primary), so it is dropped.", "dropped");
        }

        // From here the relay and its log row finish even if Dink hangs up: the post may already be on its way
        // to Discord, and abandoning it would leave an unlogged post that Dink's retry then repeats.
        var key = DinkRelayDeduplicator.KeyFor(rsn, type, command.PayloadJson!);

        if (deduplicator is not null && !await deduplicator.ShouldSendAsync(key))
            return (DinkIngestOutcome.Relayed, $"Relayed {known.Label} (repeat of a request already sent to Discord, so not sent again).", "relayed");

        DiscordSendResult send;

        try
        {
            send = await RelayWithRetriesAsync(webhook, command, CancellationToken.None);
        }
        catch
        {
            deduplicator?.Complete(key, relayed: false, clientGone: false);
            throw;
        }

        deduplicator?.Complete(key, send.Success, clientGone: ct.IsCancellationRequested);

        if (send.Success)
        {
            await RecordBigDropsAsync(type, rsn, command.PayloadJson, CancellationToken.None);
            return (DinkIngestOutcome.Relayed, $"Relayed {known.Label}.", "relayed");
        }

        return (DinkIngestOutcome.RelayFailed, $"Relaying {known.Label} failed.", send.Error);
    }

    /// <summary>An accepted LOOT request (relayed, or switched off) feeds the big-drops section. Never fails the request.</summary>
    private async Task RecordBigDropsAsync(string type, string rsn, string? payloadJson, CancellationToken ct)
    {
        if (bigDrops is null || type != "LOOT" || payloadJson is null)
            return;

        await bigDrops.RecordAsync(rsn, payloadJson, clock.GetUtcNow(), ct);
    }

    private async Task<DiscordSendResult> RelayWithRetriesAsync(
        string webhookUrl, IngestDinkNotificationCommand command, CancellationToken ct)
    {
        var result = DiscordSendResult.Fail("not attempted");

        for (var attempt = 0; attempt <= _retryDelays.Count; attempt++)
        {
            if (attempt > 0)
                await Task.Delay(_retryDelays[attempt - 1], ct);

            result = await discord.SendAsync(
                webhookUrl, command.PayloadJson!, command.Screenshot, command.ScreenshotFileName, ct);

            if (result.Success)
                return result;
        }

        return DiscordSendResult.Fail($"{result.Error} (after {_retryDelays.Count + 1} attempts)");
    }

    private async Task<bool> TokenMatchesAsync(string token, CancellationToken ct)
    {
        var stored = await tokens.GetHashAsync(ct);

        if (stored is null || string.IsNullOrEmpty(token))
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(DinkTokenHash.Compute(token)));
    }

    private static bool TryParsePayload(string? json, out string? type, out string? rsn, out string? hash)
    {
        type = rsn = hash = null;

        if (string.IsNullOrWhiteSpace(json))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return false;

            type = ReadString(doc.RootElement, "type")?.Trim().ToUpperInvariant();
            // Dink pads some names with non-breaking spaces.
            rsn = ReadString(doc.RootElement, "playerName")?.Replace(' ', ' ').Trim();
            hash = ReadString(doc.RootElement, "dinkAccountHash")?.Trim();
        }
        catch (JsonException)
        {
            return false;
        }

        return !string.IsNullOrEmpty(type) && !string.IsNullOrEmpty(rsn) && !string.IsNullOrEmpty(hash);
    }

    private static string? ReadString(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }

    private static bool IsJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return false;

        try
        {
            using var _ = JsonDocument.Parse(json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task AppendLogAsync(DinkRequestLogEntry entry)
    {
        try
        {
            await log.AppendAsync(entry);
        }
        catch (Exception ex)
        {
            CommandHandler.OnUnexpectedException?.Invoke(ex);
        }
    }
}
