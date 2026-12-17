using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Admin;

/// <summary>Checks shared by the handlers that add, rename and delete point ranks.</summary>
internal static class PointRankRules
{
    public const int MaxNameLength = 50;

    public const string OwnerOnlyError = "Only the Owner can add, rename, delete or set icons on point ranks.";

    public static async Task<bool> IsOwnerLevelAsync(IUserSummaryReadStore users, ulong actingUserId, CancellationToken ct)
    {
        var actor = await users.GetByIdAsync(actingUserId, ct);

        return actor is not null && actor.AppRole.HasOwnerAccess();
    }

    /// <summary>Returns an error message, or null when the name is acceptable for <paramref name="renaming"/> (null when adding).</summary>
    public static string? ValidateName(string? name, IReadOnlyList<RankThreshold> thresholds, RankRef? renaming)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "The rank name cannot be empty.";

        if (name.Length > MaxNameLength)
            return $"The rank name cannot be longer than {MaxNameLength} characters.";

        // Staff names are reserved too, however they are spelled (e.g. "Deputy Owner").
        var squashed = name.Replace(" ", "");

        if (Enum.GetNames<StaffRank>().Any(s => s.Equals(squashed, StringComparison.OrdinalIgnoreCase)))
            return $"'{name}' is a staff rank name and cannot be used for a point rank.";

        var clash = thresholds.FirstOrDefault(t =>
            t.Rank.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
            (renaming is null || !t.Rank.IsSameRank(renaming)));

        return clash is null ? null : $"A rank named '{clash.Rank.Name}' already exists.";
    }
}
