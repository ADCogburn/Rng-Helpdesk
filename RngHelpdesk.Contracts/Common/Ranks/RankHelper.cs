using RngHelpdesk.Contracts.Security;

namespace RngHelpdesk.Contracts.Common.Ranks;

public static class RankHelper
{
    /// <summary>The Site Administrator is shown as an Administrator, never under its own name.</summary>
    public static RankRef FromAppRole(AppRole role) =>
        RankRef.Staff(role switch
        {
            AppRole.Administrator => StaffRank.Administrator,
            AppRole.Onyx => StaffRank.Onyx,
            AppRole.Zenyte => StaffRank.Zenyte,
            AppRole.DeputyOwner => StaffRank.DeputyOwner,
            AppRole.Owner => StaffRank.Owner,
            AppRole.SiteAdministrator => StaffRank.Administrator,
            _ => throw new InvalidOperationException()
        });
}
