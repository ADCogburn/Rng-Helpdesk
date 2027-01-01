using System.Security.Cryptography;
using System.Text;

namespace RngHelpdesk.Operations.Dink;

/// <summary>
/// Stops a Dink retry from posting to Discord twice. Dink gives up on a slow request and sends the same
/// body again, so a relay can already be running, or can have reached Discord for a client that had
/// disconnected. Held in memory (one API instance runs).
/// <para>
/// Only those two cases count as duplicates. A relay that failed is forgotten, so its retry goes through,
/// and a relay whose client got its answer is forgotten, so two real identical drops both post.
/// </para>
/// </summary>
public sealed class DinkRelayDeduplicator(TimeSpan? orphanTtl = null, TimeProvider? clock = null)
{
    private readonly TimeSpan _orphanTtl = orphanTtl ?? TimeSpan.FromMinutes(2);
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Dictionary<string, TaskCompletionSource<bool>> _inFlight = new();
    private readonly Dictionary<string, DateTimeOffset> _orphans = new();
    private readonly object _lock = new();

    public static string KeyFor(string rsn, string type, string payloadJson)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payloadJson));
        return $"{rsn.ToLowerInvariant()}|{type}|{Convert.ToHexString(hash)}";
    }

    /// <summary>
    /// <c>Send</c>: the caller owns the relay and must call <see cref="Complete"/>. <c>Duplicate</c>: it was
    /// already relayed, send nothing.
    /// </summary>
    public async Task<bool> ShouldSendAsync(string key)
    {
        while (true)
        {
            Task<bool> wait;

            lock (_lock)
            {
                var now = _clock.GetUtcNow();

                foreach (var expired in _orphans.Where(o => now - o.Value >= _orphanTtl).Select(o => o.Key).ToList())
                    _orphans.Remove(expired);

                if (_orphans.Remove(key))
                    return false;

                if (!_inFlight.TryGetValue(key, out var running))
                {
                    _inFlight[key] = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    return true;
                }

                wait = running.Task;
            }

            // Another request with the same body is relaying now: if it got through, this one is a duplicate.
            if (await wait)
                return false;
        }
    }

    /// <summary>Ends the relay the caller owns. <paramref name="clientGone"/>: the client disconnected before it was answered.</summary>
    public void Complete(string key, bool relayed, bool clientGone)
    {
        TaskCompletionSource<bool>? running;

        lock (_lock)
        {
            _inFlight.Remove(key, out running);

            if (relayed && clientGone)
                _orphans[key] = _clock.GetUtcNow();
        }

        running?.TrySetResult(relayed);
    }
}
