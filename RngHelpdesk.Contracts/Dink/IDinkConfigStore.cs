namespace RngHelpdesk.Contracts.Dink;

/// <summary>Stores the single current Dink config document.</summary>
public interface IDinkConfigStore
{
    /// <summary>The stored JSON, or null when none has been saved.</summary>
    Task<string?> GetAsync(CancellationToken ct = default);

    Task SaveAsync(string json, ulong savedBy, CancellationToken ct = default);
}
