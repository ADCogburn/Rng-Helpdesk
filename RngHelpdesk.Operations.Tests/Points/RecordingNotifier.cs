using RngHelpdesk.Operations.Points;

namespace RngHelpdesk.Operations.Tests;

/// <summary>Records every points notice so tests can assert exactly what was sent.</summary>
public sealed class RecordingNotifier : IPointsAwardNotifier
{
    public List<(ulong UserId, int Points, string Reason)> Sent { get; } = [];

    public Task NotifyAsync(ulong userId, int points, string reason, CancellationToken ct = default)
    {
        Sent.Add((userId, points, reason));
        return Task.CompletedTask;
    }
}
