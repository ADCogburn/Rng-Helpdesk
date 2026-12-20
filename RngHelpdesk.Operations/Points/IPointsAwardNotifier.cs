namespace RngHelpdesk.Operations.Points;

/// <summary>
/// Tells a member they earned clan points. Every path that adds points calls this after the points are saved, so a new
/// source gets the DM for free. Implementations must never throw: a failed notice never undoes or fails the award.
/// </summary>
public interface IPointsAwardNotifier
{
    Task NotifyAsync(ulong userId, int points, string reason, CancellationToken ct = default);
}
