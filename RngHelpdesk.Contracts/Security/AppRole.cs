namespace RngHelpdesk.Contracts.Security;

/// <summary>
/// Explicit values are persisted in stored events; never renumber or reuse them. Numeric order is
/// not authority order; use <see cref="AppRoleExtensions.Authority"/> to compare roles.
/// </summary>
public enum AppRole
{
    Member = 0,
    Administrator = 1,
    DeputyOwner = 2,
    Owner = 3,
    Onyx = 4,
    Zenyte = 5,
    SiteAdministrator = 6
}
