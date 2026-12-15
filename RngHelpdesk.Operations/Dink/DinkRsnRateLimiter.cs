namespace RngHelpdesk.Operations.Dink;

/// <summary>
/// Sliding-window limit per RSN, held in memory (one API instance runs). Only called for RSNs that
/// are linked to an active member, so the number of keys is bounded by the clan.
/// </summary>
public sealed class DinkRsnRateLimiter(int limit = 60, TimeSpan? window = null, TimeProvider? clock = null)
{
    private readonly TimeSpan _window = window ?? TimeSpan.FromMinutes(1);
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Dictionary<string, Queue<DateTimeOffset>> _hits = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    /// <summary>True when the request is within the limit (and is counted).</summary>
    public bool TryAcquire(string rsn)
    {
        var now = _clock.GetUtcNow();

        lock (_lock)
        {
            if (!_hits.TryGetValue(rsn, out var queue))
                _hits[rsn] = queue = new Queue<DateTimeOffset>();

            while (queue.Count > 0 && now - queue.Peek() >= _window)
                queue.Dequeue();

            if (queue.Count >= limit)
                return false;

            queue.Enqueue(now);
            return true;
        }
    }
}
