namespace RngHelpdesk.Contracts.Dink;

/// <summary>Stores the SHA-256 hash of the shared token that Dink puts in the ingest URL.</summary>
public interface IDinkTokenStore
{
    /// <summary>The stored hash, or null when no token has been issued (every ingest is then rejected).</summary>
    Task<string?> GetHashAsync(CancellationToken ct = default);

    Task SetHashAsync(string hash, ulong rotatedBy, CancellationToken ct = default);

    /// <summary>When the token was last rotated, or null when none has been issued.</summary>
    Task<DateTimeOffset?> GetRotatedUtcAsync(CancellationToken ct = default);
}

/// <summary>Binds a RuneScape name to the first <c>dinkAccountHash</c> seen for it.</summary>
public interface IDinkAccountBindingStore
{
    /// <summary>
    /// Binds <paramref name="accountHash"/> to the RSN unless one is already bound, and returns the hash
    /// that is bound afterwards (the new one, or the earlier one on a mismatch).
    /// </summary>
    Task<string> BindIfUnseenAsync(string rsn, string accountHash, CancellationToken ct = default);
}

/// <summary>Append-only record of every ingest request.</summary>
public interface IDinkRequestLog
{
    Task AppendAsync(DinkRequestLogEntry entry, CancellationToken ct = default);

    /// <summary>Newest first. <paramref name="page"/> starts at 1.</summary>
    Task<(IReadOnlyList<DinkLogItem> Items, int Total)> QueryAsync(
        DinkLogFilter filter, int page, int pageSize, CancellationToken ct = default);
}

/// <param name="Outcome">The <c>DinkIngestOutcome</c> name.</param>
/// <param name="PayloadJson">The payload as received, or null when it was not valid JSON. Never a screenshot.</param>
/// <param name="DiscordOutcome">"relayed", "dropped", a failure description, or null when nothing was attempted.</param>
public sealed record DinkRequestLogEntry(
    DateTimeOffset ReceivedUtc,
    string? Type,
    string? Rsn,
    string? AccountHash,
    bool Accepted,
    string Outcome,
    string Reason,
    string? DiscordOutcome,
    string? PayloadJson);

/// <summary>Sends one payload (and optional screenshot) to one Discord webhook.</summary>
public interface IDiscordWebhookClient
{
    Task<DiscordSendResult> SendAsync(
        string webhookUrl,
        string payloadJson,
        byte[]? screenshot,
        string? screenshotFileName,
        CancellationToken ct = default);
}

public sealed record DiscordSendResult(bool Success, string? Error)
{
    public static DiscordSendResult Ok() => new(true, null);
    public static DiscordSendResult Fail(string error) => new(false, error);
}
