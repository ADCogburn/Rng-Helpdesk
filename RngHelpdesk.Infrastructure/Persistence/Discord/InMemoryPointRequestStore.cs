using RngHelpdesk.Contracts.PointRequests;

namespace RngHelpdesk.Infrastructure.Persistence.Discord;

/// <summary>In-memory point request store, for tests.</summary>
public sealed class InMemoryPointRequestStore : IPointRequestStore
{
    private readonly List<PointRequest> _requests = [];

    public IReadOnlyList<PointRequest> All => _requests;
    public Dictionary<long, string?> DeclineReasons { get; } = [];
    public Dictionary<long, string?> ImageUrls { get; } = [];

    public Task<int> CountPendingAsync(ulong discordId, CancellationToken ct = default) =>
        Task.FromResult(_requests.Count(r => r.DiscordId == discordId && r.Status == PointRequestStatus.Pending));

    public Task<PointRequest> AddPendingAsync(NewPointRequest request, CancellationToken ct = default)
    {
        var added = new PointRequest(_requests.Count + 1, request.DiscordId, request.DiscordUsername, request.Description, PointRequestStatus.Pending, null);
        _requests.Add(added);
        return Task.FromResult(added);
    }

    public Task<PointRequest?> GetAsync(long id, CancellationToken ct = default) =>
        Task.FromResult(_requests.FirstOrDefault(r => r.Id == id));

    public Task AttachReviewAsync(long id, string messageId, string? imageUrl, CancellationToken ct = default)
    {
        ImageUrls[id] = imageUrl;
        return Task.CompletedTask;
    }

    public Task<bool> TryDecideAsync(long id, PointRequestStatus status, int? points, string? declineReason, ulong decidedBy, CancellationToken ct = default)
    {
        var index = _requests.FindIndex(r => r.Id == id && r.Status == PointRequestStatus.Pending);
        if (index < 0) return Task.FromResult(false);
        _requests[index] = _requests[index] with { Status = status, Points = points };
        DeclineReasons[id] = declineReason;
        return Task.FromResult(true);
    }

    public Task ReopenAsync(long id, CancellationToken ct = default)
    {
        var index = _requests.FindIndex(r => r.Id == id);
        if (index >= 0) _requests[index] = _requests[index] with { Status = PointRequestStatus.Pending, Points = null };
        return Task.CompletedTask;
    }

    public Task DeletePendingAsync(long id, CancellationToken ct = default)
    {
        _requests.RemoveAll(r => r.Id == id && r.Status == PointRequestStatus.Pending);
        return Task.CompletedTask;
    }
}
