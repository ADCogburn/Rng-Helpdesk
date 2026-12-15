using RngHelpdesk.Contracts.Security;

namespace RngHelpdesk.Contracts.Common.Ranks;

public static class RankHelper
{
    /// <summary>Staff ranks are assigned, never earned: Administrator and above.</summary>
    public static bool IsStaffRank(Rank rank) => rank >= Rank.Administrator;

    public static bool IsPointRank(Rank rank) => !IsStaffRank(rank);

    /// <summary>The Site Administrator is shown as an Administrator, never under its own name.</summary>
    public static Rank FromAppRole(AppRole role) =>
        role switch
        {
            AppRole.Administrator => Rank.Administrator,
            AppRole.Onyx => Rank.Onyx,
            AppRole.Zenyte => Rank.Zenyte,
            AppRole.DeputyOwner => Rank.DeputyOwner,
            AppRole.Owner => Rank.Owner,
            AppRole.SiteAdministrator => Rank.Administrator,
            _ => throw new InvalidOperationException()
        };
}
