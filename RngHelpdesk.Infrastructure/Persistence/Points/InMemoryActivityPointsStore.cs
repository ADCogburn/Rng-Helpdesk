using RngHelpdesk.Contracts.Points;

namespace RngHelpdesk.Infrastructure.Persistence.Points;

/// <summary>For tests.</summary>
public sealed class InMemoryActivityPointsStore : IActivityPointsStore
{
    private ActivityPointsSettings _settings = ActivityPointsSettings.Default;
    private readonly HashSet<DateOnly> _done = [];
    private readonly HashSet<(DateOnly, ulong)> _claims = [];

    public Task<ActivityPointsSettings> GetSettingsAsync(CancellationToken ct = default) => Task.FromResult(_settings);

    public Task SaveSettingsAsync(int minimumXp, int points, ulong actingUserId, CancellationToken ct = default)
    {
        _settings = new ActivityPointsSettings(minimumXp, points, actingUserId, DateTimeOffset.UtcNow);
        return Task.CompletedTask;
    }

    public Task<bool> IsMonthDoneAsync(DateOnly monthStart, CancellationToken ct = default) => Task.FromResult(_done.Contains(monthStart));

    public Task MarkMonthDoneAsync(DateOnly monthStart, DateTimeOffset at, CancellationToken ct = default)
    {
        _done.Add(monthStart);
        return Task.CompletedTask;
    }

    public Task<IReadOnlySet<ulong>> GetClaimedAsync(DateOnly monthStart, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlySet<ulong>>(_claims.Where(c => c.Item1 == monthStart).Select(c => c.Item2).ToHashSet());

    public Task<bool> TryClaimAsync(DateOnly monthStart, ulong userId, int points, DateTimeOffset at, CancellationToken ct = default) =>
        Task.FromResult(_claims.Add((monthStart, userId)));

    public Task ReleaseClaimAsync(DateOnly monthStart, ulong userId, CancellationToken ct = default)
    {
        _claims.Remove((monthStart, userId));
        return Task.CompletedTask;
    }
}
