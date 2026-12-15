namespace RngHelpdesk.Contracts.Dink;

/// <summary>One notification POSTed by Dink. <see cref="PayloadJson"/> is the raw Discord-style payload.</summary>
public sealed record IngestDinkNotificationCommand(
    string Token,
    string? PayloadJson,
    byte[]? Screenshot = null,
    string? ScreenshotFileName = null);

public sealed record IngestDinkNotificationResponse(DinkIngestOutcome Outcome);

/// <summary>What happened to one ingest request. Everything except Relayed and Dropped is a rejection or failure.</summary>
public enum DinkIngestOutcome
{
    Relayed,
    Dropped,
    InvalidToken,
    InvalidPayload,
    UnknownPlayer,
    InactiveMember,
    HashMismatch,
    RateLimited,
    NoWebhook,
    RelayFailed
}
