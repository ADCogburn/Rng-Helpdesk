using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Ranks;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Admin;

/// <summary>
/// Compares every active member's site rank with their role in the clan's Wise Old Man group, so staff know whose
/// in-game rank to change. A role matches a rank when their names are equal after lower-casing and dropping spaces and underscores. A member with several RSNs is compared on the first RSN found in the group.
/// </summary>
public sealed class GetRankSyncHandler(
    IUserSummaryReadStore users, IWomClient wom, IRankThresholdProvider thresholds)
    : IQueryHandler<GetRankSyncQuery, RankSyncView>
{
    public const string StaffOnlyError = "Only staff can see rank differences.";

    public static string RoleKey(string name) => new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    public async Task<QueryResult<RankSyncView>> Handle(GetRankSyncQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await users.GetByIdAsync(query.ActingUserId, cancellationToken);
        if (actor is null || !actor.IsActive || !actor.AppRole.IsStaff())
            return QueryResult<RankSyncView>.Fail(StaffOnlyError);

        if (!wom.LinksToGroup)
            return QueryResult<RankSyncView>.Ok(new RankSyncView(false, null, []));

        IReadOnlyList<WomGroupMember> group;
        try
        {
            group = await wom.GetGroupMembersAsync(cancellationToken);
        }
        catch (WomException ex)
        {
            return QueryResult<RankSyncView>.Ok(new RankSyncView(true, ex.Message, []));
        }

        // Lowest to highest: point ranks by points, then the staff ranks in code order.
        var order = (await thresholds.GetThresholdsAsync(cancellationToken))
            .Where(t => !t.IsStaff).OrderBy(t => t.PointsRequired).Select(t => RoleKey(t.Rank.Name))
            .Concat(Enum.GetValues<StaffRank>().Select(s => RoleKey(s.ToString())))
            .ToList();

        var roles = new Dictionary<string, string>();
        foreach (var m in group)
            roles[m.Username.Trim().ToLowerInvariant()] = m.Role;

        var items = new List<RankSyncItem>();

        foreach (var member in (await users.GetAllAsync(cancellationToken)).Where(u => u.IsActive && u.RunescapeAccounts.Count > 0))
        {
            var rsn = member.RunescapeAccounts.Select(a => a.Username)
                .FirstOrDefault(n => roles.ContainsKey(n.Trim().ToLowerInvariant()));

            if (rsn is null)
            {
                items.Add(new RankSyncItem(member.UserId, member.RunescapeAccounts[0].Username, member.Rank.Name, null, RankSyncStatus.NotInGroup));
                continue;
            }

            var role = roles[rsn.Trim().ToLowerInvariant()];
            var siteKey = RoleKey(member.Rank.Name);
            var roleKey = RoleKey(role);

            if (siteKey == roleKey)
                continue;

            var site = order.IndexOf(siteKey);
            var clan = order.IndexOf(roleKey);
            var status = site < 0 || clan < 0 ? RankSyncStatus.Mismatch
                : site > clan ? RankSyncStatus.NeedsRankUp : RankSyncStatus.ClanRankHigher;
            items.Add(new RankSyncItem(member.UserId, rsn, member.Rank.Name, role, status));
        }

        return QueryResult<RankSyncView>.Ok(new RankSyncView(true, null,
            items.OrderBy(i => i.Status).ThenBy(i => i.Rsn, StringComparer.OrdinalIgnoreCase).ToList()));
    }
}
