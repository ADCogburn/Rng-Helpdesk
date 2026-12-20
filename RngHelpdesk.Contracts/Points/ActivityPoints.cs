namespace RngHelpdesk.Contracts.Points;

/// <summary>Owner-level settings for the monthly activity award.</summary>
public sealed record ActivityPointsSettings(int MinimumXp, int Points, ulong? UpdatedBy, DateTimeOffset? UpdatedUtc)
{
    public const int DefaultMinimumXp = 150_000;
    public const int DefaultPoints = 5;

    public static ActivityPointsSettings Default { get; } = new(DefaultMinimumXp, DefaultPoints, null, null);
}

public sealed class GetActivityPointsSettingsQuery
{
    public ulong ActingUserId { get; init; }
}

public sealed record SaveActivityPointsSettingsCommand(int MinimumXp, int Points, ulong ActingUserId = 0);

/// <summary>Settings plus who last saved them, for the admin page.</summary>
public sealed record ActivityPointsSettingsView(int MinimumXp, int Points, string? UpdatedBy, DateTimeOffset? UpdatedUtc);

/// <summary>Storage for the settings, the once-per-month marker and the once-per-member-per-month award rows.</summary>
public interface IActivityPointsStore
{
    /// <summary>The saved settings, or the defaults until someone saves.</summary>
    Task<ActivityPointsSettings> GetSettingsAsync(CancellationToken ct = default);
    Task SaveSettingsAsync(int minimumXp, int points, ulong actingUserId, CancellationToken ct = default);

    /// <summary>True once every member has been judged for the month that starts at <paramref name="monthStart"/> (UTC).</summary>
    Task<bool> IsMonthDoneAsync(DateOnly monthStart, CancellationToken ct = default);
    Task MarkMonthDoneAsync(DateOnly monthStart, DateTimeOffset at, CancellationToken ct = default);

    /// <summary>Members who already have an award row for the month.</summary>
    Task<IReadOnlySet<ulong>> GetClaimedAsync(DateOnly monthStart, CancellationToken ct = default);
    /// <summary>Records the award; false when the member already has one for that month, so it is paid once.</summary>
    Task<bool> TryClaimAsync(DateOnly monthStart, ulong userId, int points, DateTimeOffset at, CancellationToken ct = default);
    /// <summary>Removes a claim whose points could not be applied, so a later run can try again.</summary>
    Task ReleaseClaimAsync(DateOnly monthStart, ulong userId, CancellationToken ct = default);
}
