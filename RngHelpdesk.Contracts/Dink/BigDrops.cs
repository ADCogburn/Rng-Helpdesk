namespace RngHelpdesk.Contracts.Dink;

/// <summary>One item from an accepted LOOT notification whose stack (quantity x price each) is worth at least <see cref="BigDrops.MinimumStackValue"/> gp.</summary>
public sealed record NewBigDrop(
    DateTimeOffset RecordedUtc, string Rsn, int ItemId, string ItemName, int Quantity, long PriceEach, string? Source);

/// <summary>A stored big drop. <see cref="Id"/> breaks ties between drops recorded at the same instant.</summary>
public sealed record BigDropItem(
    long Id, DateTimeOffset RecordedUtc, string Rsn, int ItemId, string ItemName, int Quantity, long PriceEach, string? Source);

public static class BigDrops
{
    /// <summary>An item stack (quantity x price each) must be worth at least this many gp to count as a big drop.</summary>
    public const long MinimumStackValue = 1_000_000;
}

public interface IBigDropStore
{
    Task AddAsync(IReadOnlyList<NewBigDrop> drops, CancellationToken ct = default);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<BigDropItem>> GetLatestAsync(int count, CancellationToken ct = default);

    /// <summary>Every drop recorded in [fromUtc, toUtc), in no particular order.</summary>
    Task<IReadOnlyList<BigDropItem>> GetInRangeAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);
}

/// <summary>An item's icon image, kept in the database.</summary>
public sealed record ItemIcon(byte[] Content, string ContentType);

public interface IItemIconStore
{
    Task<bool> ExistsAsync(int itemId, CancellationToken ct = default);
    Task<ItemIcon?> GetAsync(int itemId, CancellationToken ct = default);
    Task<IReadOnlySet<int>> GetStoredIdsAsync(IReadOnlyCollection<int> itemIds, CancellationToken ct = default);
    Task SaveAsync(int itemId, ItemIcon icon, CancellationToken ct = default);
}

/// <summary>Downloads an item's icon: from the OSRS Wiki by name, else from the RuneLite icon cache by id. Returns null when it cannot be had; never throws for a failed download.</summary>
public interface IItemIconFetcher
{
    Task<ItemIcon?> FetchAsync(int itemId, string itemName, CancellationToken ct = default);
}

/// <summary>Records the big drops in an accepted LOOT payload. Never throws: a failure must not fail ingest.</summary>
public interface IBigDropRecorder
{
    Task RecordAsync(string rsn, string payloadJson, DateTimeOffset now, CancellationToken ct = default);
}
