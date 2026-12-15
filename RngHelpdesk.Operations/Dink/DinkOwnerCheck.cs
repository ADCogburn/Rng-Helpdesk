using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Dink;

internal static class DinkOwnerCheck
{
    public const string OwnerOnlyError = "Only the Owner can edit the Dink routing and token.";

    public static async Task<bool> IsOwnerLevelAsync(IUserSummaryReadStore users, ulong actingUserId, CancellationToken ct)
    {
        var actor = await users.GetByIdAsync(actingUserId, ct);
        return actor is not null && actor.AppRole.HasOwnerAccess();
    }
}
