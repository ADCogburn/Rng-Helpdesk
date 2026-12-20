using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Operations.Dink;

/// <summary>
/// Keeps <c>dink.clog_rarity</c> fresh: downloads the rarity data when the table is empty or older than a week.
/// A failed download keeps the old rows and is reported by the caller; it never throws.
/// </summary>
public sealed class ClogRarityRefresher(IClogRarityStore store, IClogRarityFetcher fetcher, TimeProvider clock)
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

    /// <returns>True when new data was stored.</returns>
    public async Task<bool> RefreshIfDueAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();

        if (await store.GetFetchedUtcAsync(ct) is { } last && now - last < MaxAge)
            return false;

        if (await fetcher.FetchAsync(ct) is not { Count: > 0 } items)
            return false;

        await store.ReplaceAllAsync(items, now, ct);
        return true;
    }
}
