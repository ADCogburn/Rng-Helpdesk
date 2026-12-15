namespace RngHelpdesk.Contracts.Security;

public static class AppRoleExtensions
{
    /// <summary>
    /// How much authority a role carries, for "ranked strictly below" checks. The four admin tiers
    /// differ only in this ordering, not in what they can access.
    /// </summary>
    public static int Authority(this AppRole role) => role switch
    {
        AppRole.Member => 0,
        AppRole.Administrator => 1,
        AppRole.Onyx => 2,
        AppRole.Zenyte => 3,
        AppRole.DeputyOwner => 4,
        AppRole.Owner => 5,
        AppRole.SiteAdministrator => 6,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
    };

    /// <summary>Whether the role grants access to the admin console.</summary>
    public static bool IsStaff(this AppRole role) => role != AppRole.Member;

    /// <summary>Owner-level access: the Owner and the hidden Site Administrator.</summary>
    public static bool HasOwnerAccess(this AppRole role) => role is AppRole.Owner or AppRole.SiteAdministrator;

    /// <summary>
    /// The role as <paramref name="viewer"/> may see it. The Site Administrator is hidden: everyone
    /// but another Site Administrator sees an ordinary Administrator.
    /// </summary>
    public static AppRole VisibleTo(this AppRole role, AppRole viewer) =>
        role == AppRole.SiteAdministrator && viewer != AppRole.SiteAdministrator
            ? AppRole.Administrator
            : role;

    /// <summary>The names of every role that grants admin console access.</summary>
    public static IReadOnlyList<string> StaffRoleNames { get; } =
        Enum.GetValues<AppRole>().Where(r => r.IsStaff()).Select(r => r.ToString()).ToList();

    public static IReadOnlyList<string> OwnerAccessRoleNames { get; } =
        Enum.GetValues<AppRole>().Where(r => r.HasOwnerAccess()).Select(r => r.ToString()).ToList();
}
