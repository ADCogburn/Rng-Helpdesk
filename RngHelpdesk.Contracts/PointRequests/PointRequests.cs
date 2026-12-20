namespace RngHelpdesk.Contracts.PointRequests;

public enum PointRequestStatus
{
    Pending,
    Approved,
    Declined
}

public sealed record NewPointRequest(ulong DiscordId, string DiscordUsername, string Description);

public sealed record PointRequest(
    long Id,
    ulong DiscordId,
    string DiscordUsername,
    string Description,
    PointRequestStatus Status,
    int? Points);

/// <summary>Point requests made through the Discord /request-points command, kept forever.</summary>
public interface IPointRequestStore
{
    Task<int> CountPendingAsync(ulong discordId, CancellationToken ct = default);

    Task<PointRequest> AddPendingAsync(NewPointRequest request, CancellationToken ct = default);

    Task<PointRequest?> GetAsync(long id, CancellationToken ct = default);

    /// <summary>Remembers where the review message and its re-posted screenshot live.</summary>
    Task AttachReviewAsync(long id, string messageId, string? imageUrl, CancellationToken ct = default);

    /// <summary>Moves a pending request to <paramref name="status"/>. False when it was no longer pending.</summary>
    Task<bool> TryDecideAsync(long id, PointRequestStatus status, int? points, string? declineReason, ulong decidedBy, CancellationToken ct = default);

    /// <summary>Puts a decided request back to pending, when applying its points failed.</summary>
    Task ReopenAsync(long id, CancellationToken ct = default);

    /// <summary>Removes a pending request, e.g. when it could not be posted for review.</summary>
    Task DeletePendingAsync(long id, CancellationToken ct = default);
}
