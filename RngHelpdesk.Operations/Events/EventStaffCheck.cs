using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Events;

internal static class EventStaffCheck
{
    public const string StaffOnlyError = "Only staff can manage events.";

    public static async Task<bool> IsStaffAsync(IUserSummaryReadStore users, ulong actingUserId, CancellationToken ct)
    {
        var actor = await users.GetByIdAsync(actingUserId, ct);
        return actor is { IsActive: true } && actor.AppRole.IsStaff();
    }
}
