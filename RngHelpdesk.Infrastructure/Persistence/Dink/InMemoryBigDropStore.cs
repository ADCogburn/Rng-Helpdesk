using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>In-memory big drop and item icon stores in one object, for tests.</summary>
public sealed class InMemoryBigDropStore : IBigDropStore, IItemIconStore
{
    private readonly List<BigDropItem> _drops = [];
    private readonly Dictionary<int, ItemIcon> _icons = [];

    public Task AddAsync(IReadOnlyList<NewBigDrop> drops, CancellationToken ct = default)
    {
        foreach (var d in drops)
            _drops.Add(new BigDropItem(_drops.Count + 1, d.RecordedUtc, d.Rsn, d.ItemId, d.ItemName, d.Quantity, d.PriceEach, d.Source));

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<BigDropItem>> GetLatestAsync(int count, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<BigDropItem>>(
            _drops.OrderByDescending(d => d.RecordedUtc).ThenByDescending(d => d.Id).Take(count).ToList());

    public Task<IReadOnlyList<BigDropItem>> GetInRangeAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<BigDropItem>>(_drops.Where(d => d.RecordedUtc >= fromUtc && d.RecordedUtc < toUtc).ToList());

    public Task<bool> ExistsAsync(int itemId, CancellationToken ct = default) => Task.FromResult(_icons.ContainsKey(itemId));

    public Task<ItemIcon?> GetAsync(int itemId, CancellationToken ct = default)
        => Task.FromResult(_icons.GetValueOrDefault(itemId));

    public Task<IReadOnlySet<int>> GetStoredIdsAsync(IReadOnlyCollection<int> itemIds, CancellationToken ct = default)
        => Task.FromResult<IReadOnlySet<int>>(itemIds.Where(_icons.ContainsKey).ToHashSet());

    public Task SaveAsync(int itemId, ItemIcon icon, CancellationToken ct = default)
    {
        _icons.TryAdd(itemId, icon);
        return Task.CompletedTask;
    }
}
