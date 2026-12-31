using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Points;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Points;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Points;

/// <summary>Newest point changes across all members, for any staff role.</summary>
public sealed class GetRecentPointChangesHandler(IPointHistoryReadStore history, IUserSummaryReadStore users)
    : IQueryHandler<GetRecentPointChangesQuery, IReadOnlyList<RecentPointChangeView>>
{
    public const string StaffOnlyError = "Only staff can see recent changes.";
    public const int MaxTake = 500;

    public async Task<QueryResult<IReadOnlyList<RecentPointChangeView>>> Handle(GetRecentPointChangesQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await users.GetByIdAsync(query.ActingUserId, cancellationToken);
        if (actor is null || !actor.AppRole.IsStaff())
            return QueryResult<IReadOnlyList<RecentPointChangeView>>.Fail(StaffOnlyError);

        var take = Math.Clamp(query.Take, 1, MaxTake);
        var changes = await history.GetRecentPointChangesAsync(take, cancellationToken);
        var members = (await users.GetAllAsync(cancellationToken)).ToDictionary(u => u.UserId);

        var views = changes.Select(c =>
        {
            members.TryGetValue(c.UserId, out var member);
            var name = member?.RunescapeAccounts.FirstOrDefault()?.Username
                       ?? member?.DiscordAccount.Username
                       ?? c.UserId.ToString();
            return new RecentPointChangeView(c.UserId, name, c.Item.Delta, c.Item.Reason, SourceOf(c.Item.Reason),
                c.Item.OccurredAt, c.Item.RankBefore, c.Item.RankAfter);
        }).ToList();

        return QueryResult<IReadOnlyList<RecentPointChangeView>>.Ok(views);
    }

    /// <summary>Reasons are written by <c>ActivityPointsRunner</c> ("monthly activity, ...") and <c>EventLifecycle</c> ("Event: ...").</summary>
    public static string SourceOf(string reason) =>
        reason.StartsWith("monthly activity", StringComparison.OrdinalIgnoreCase) ? "Activity"
        : reason.StartsWith("Event:", StringComparison.OrdinalIgnoreCase) ? "Event"
        : "Other";
}
