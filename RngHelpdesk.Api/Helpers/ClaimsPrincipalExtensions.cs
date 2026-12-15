using System.Security.Claims;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Users.Queries;

namespace RngHelpdesk.Api.Helpers;

public static class ClaimsPrincipalExtensions
{
    public static ulong GetUserId(this ClaimsPrincipal user)
    {
        var userIdClaim = user.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier);

        if (userIdClaim == null || !ulong.TryParse(userIdClaim.Value, out var userId))
            throw new InvalidOperationException("User ID claim is missing or invalid.");

        return userId;
    }

    public static AppRole GetAppRole(this ClaimsPrincipal user) =>
        Enum.TryParse<AppRole>(user.FindFirstValue(ClaimTypes.Role), out var role) ? role : AppRole.Member;

    /// <summary>Hides the Site Administrator's role from anyone but another Site Administrator.</summary>
    public static GetUserResponse VisibleTo(this GetUserResponse response, ClaimsPrincipal viewer) =>
        response with { AppRole = response.AppRole.VisibleTo(viewer.GetAppRole()) };
}
