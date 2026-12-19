namespace RngHelpdesk.Domain.Events;

/// <summary>Persisted by name, so never rename a value.</summary>
public enum EventStatus
{
    Upcoming,
    Live,
    /// <summary>Ended, waiting on final data. No further progress counts and no points are awarded yet.</summary>
    Finalizing,
    Completed,
    Cancelled
}
