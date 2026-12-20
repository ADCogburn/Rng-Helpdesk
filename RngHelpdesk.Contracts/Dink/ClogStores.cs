namespace RngHelpdesk.Contracts.Dink;

/// <summary>An accepted COLLECTION request from <c>dink.request_log</c>, payload as received.</summary>
public sealed record ClogLogItem(long Id, DateTimeOffset ReceivedUtc, string Rsn, string? PayloadJson);

public interface IDinkClogStore
{
    /// <summary>Every accepted COLLECTION request received in [fromUtc, toUtc), in no particular order.</summary>
    Task<IReadOnlyList<ClogLogItem>> GetCollectionsInRangeAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);
}

/// <summary>How common a collection log item is: the percentage of players who have it.</summary>
public sealed record ClogRarity(int ItemId, string Name, string Tab, double CompletionPercent);

public interface IClogRarityStore
{
    Task<IReadOnlyList<ClogRarity>> GetAllAsync(CancellationToken ct = default);

    /// <summary>When the data was last replaced, or null when the table is empty.</summary>
    Task<DateTimeOffset?> GetFetchedUtcAsync(CancellationToken ct = default);

    /// <summary>Replaces every row with <paramref name="items"/> in one step.</summary>
    Task ReplaceAllAsync(IReadOnlyList<ClogRarity> items, DateTimeOffset fetchedUtc, CancellationToken ct = default);
}

/// <summary>Downloads the collection log rarity data. Returns null when it cannot be had or read; never throws for a failed download.</summary>
public interface IClogRarityFetcher
{
    Task<IReadOnlyList<ClogRarity>?> FetchAsync(CancellationToken ct = default);
}
