namespace RngHelpdesk.Domain.Events;

/// <summary>Persisted by name, so never rename a value.</summary>
public enum EventCategory
{
    /// <summary>Gain XP in one or more skills, optionally racing to a target.</summary>
    XpRace,
    /// <summary>Timed, most XP gained.</summary>
    Skilling,
    /// <summary>Timed, most kills gained.</summary>
    Bossing
}
