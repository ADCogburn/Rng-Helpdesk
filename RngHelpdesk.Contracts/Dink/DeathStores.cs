namespace RngHelpdesk.Contracts.Dink;

/// <summary>An accepted DEATH request from <c>dink.request_log</c>, payload as received.</summary>
public sealed record DeathLogItem(long Id, DateTimeOffset ReceivedUtc, string Rsn, string? PayloadJson);

public interface IDinkDeathStore
{
    /// <summary>Every accepted DEATH request received in [fromUtc, toUtc), in no particular order.</summary>
    Task<IReadOnlyList<DeathLogItem>> GetDeathsInRangeAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);
}

/// <summary>An NPC's image, kept in the database.</summary>
public sealed record NpcImage(byte[] Content, string ContentType);

public interface INpcImageStore
{
    Task<NpcImage?> GetAsync(string key, CancellationToken ct = default);
    Task<IReadOnlySet<string>> GetStoredKeysAsync(IReadOnlyCollection<string> keys, CancellationToken ct = default);
    Task SaveAsync(string key, NpcImage image, CancellationToken ct = default);
}

/// <summary>Downloads an NPC's image from the OSRS Wiki by name. Returns null when it cannot be had; never throws for a failed download.</summary>
public interface INpcImageFetcher
{
    Task<NpcImage?> FetchAsync(string npcName, CancellationToken ct = default);
}
