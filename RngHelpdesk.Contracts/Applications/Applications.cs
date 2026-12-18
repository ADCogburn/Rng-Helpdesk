namespace RngHelpdesk.Contracts.Applications;

public enum ApplicationStatus
{
    Pending,
    Approved,
    Declined
}

public sealed record NewApplication(
    ulong DiscordId,
    string DiscordUsername,
    IReadOnlyList<string> Rsns,
    string FavoriteBoss,
    IReadOnlyList<string> Interests,
    string HowFound);

public sealed record ClanApplication(
    long Id,
    ulong DiscordId,
    string DiscordUsername,
    IReadOnlyList<string> Rsns,
    string FavoriteBoss,
    IReadOnlyList<string> Interests,
    string HowFound,
    ApplicationStatus Status);

/// <summary>Applications made through the Discord /apply command, kept until staff decide them.</summary>
public interface IApplicationStore
{
    Task<bool> HasPendingAsync(ulong discordId, CancellationToken ct = default);

    /// <summary>Stores a pending application; null when that Discord ID already has one pending.</summary>
    Task<ClanApplication?> AddPendingAsync(NewApplication application, CancellationToken ct = default);

    Task<ClanApplication?> GetAsync(long id, CancellationToken ct = default);

    /// <summary>Moves a pending application to <paramref name="status"/>. False when it was no longer pending.</summary>
    Task<bool> TryDecideAsync(long id, ApplicationStatus status, ulong decidedBy, CancellationToken ct = default);

    /// <summary>Removes a pending application, e.g. when it could not be posted for review.</summary>
    Task DeletePendingAsync(long id, CancellationToken ct = default);
}
