using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>In-memory rarity store, for tests.</summary>
public sealed class InMemoryClogRarityStore : IClogRarityStore
{
    public List<ClogRarity> Items { get; private set; } = [];
    public DateTimeOffset? FetchedUtc { get; set; }

    public Task<IReadOnlyList<ClogRarity>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ClogRarity>>(Items.ToList());

    public Task<DateTimeOffset?> GetFetchedUtcAsync(CancellationToken ct = default) => Task.FromResult(FetchedUtc);

    public Task ReplaceAllAsync(IReadOnlyList<ClogRarity> items, DateTimeOffset fetchedUtc, CancellationToken ct = default)
    {
        Items = items.ToList();
        FetchedUtc = fetchedUtc;
        return Task.CompletedTask;
    }
}
