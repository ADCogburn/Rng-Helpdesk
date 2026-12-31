using RngHelpdesk.Contracts.Points.Views;

namespace RngHelpdesk.Infrastructure.Points;

public interface IPointHistoryReadStore
{
    Task<IReadOnlyList<PointHistoryItem>> GetPointHistoryForUserAsync(ulong userId, CancellationToken ct = default);
    /// <summary>The newest point changes (not role changes or account creation) across all members.</summary>
    Task<IReadOnlyList<RecentPointChange>> GetRecentPointChangesAsync(int take, CancellationToken ct = default);
    Task<int> GetCountForUserAsync(ulong userId, CancellationToken ct = default);
}

public sealed record RecentPointChange(ulong UserId, PointHistoryItem Item);
