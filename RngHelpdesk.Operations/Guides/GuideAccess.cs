using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Guides;

/// <summary>Who may read, edit and administer the Guides, and how a member is named on a page.</summary>
public sealed class GuideAccess(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
{
    public const string DefaultRankName = "Mithril";
    public const string MembersOnlyError = "Only members can use the guides.";
    public const string CannotEditError = "You can't edit guides yet.";
    public const string StaffOnlyError = "Only staff can do that.";
    public const string LockedError = "This page is locked: only staff can edit it.";

    /// <summary>The acting member when active, else null.</summary>
    public async Task<UserSummaryReadModel?> MemberAsync(ulong id, CancellationToken ct) =>
        await users.GetByIdAsync(id, ct) is { IsActive: true } m ? m : null;

    public static bool IsStaff(UserSummaryReadModel m) => m.AppRole.IsStaff();

    /// <summary>The point rank members need to edit: the Owner's choice, else Mithril, else the lowest rank (anyone).</summary>
    public async Task<RankThreshold?> MinimumRankAsync(CancellationToken ct)
    {
        var point = (await thresholds.GetThresholdsAsync(ct)).Where(t => !t.IsStaff).ToList();
        if (await store.GetMinimumRankIdAsync(ct) is { } id && point.FirstOrDefault(t => t.Rank.Id == id) is { } chosen)
            return chosen;

        return point.FirstOrDefault(t => string.Equals(t.Rank.Name, DefaultRankName, StringComparison.OrdinalIgnoreCase))
               ?? point.OrderBy(t => t.PointsRequired).FirstOrDefault();
    }

    public async Task<bool> CanEditAsync(UserSummaryReadModel m, CancellationToken ct) =>
        IsStaff(m) || (await MinimumRankAsync(ct) is { } min ? m.ClanPoints >= min.PointsRequired : true);

    /// <summary>The RSN a member chose to be shown as, else their first linked RSN, else their Discord name.</summary>
    public async Task<string> DisplayNameAsync(ulong memberId, CancellationToken ct)
    {
        if (await store.GetDisplayNameAsync(memberId, ct) is { Length: > 0 } chosen)
            return chosen;

        if (await users.GetByIdAsync(memberId, ct) is not { } m)
            return "Unknown member";

        return m.RunescapeAccounts.FirstOrDefault()?.Username ?? m.DiscordAccount.Username;
    }

    public async Task<GuidePageView> ViewAsync(GuidePage page, UserSummaryReadModel viewer, CancellationToken ct)
    {
        var version = await store.GetVersionAsync(page.Id, page.CurrentVersion, ct)
                      ?? throw new InvalidOperationException($"Page {page.Id} has no version {page.CurrentVersion}.");
        var section = page.SectionId is { } sid ? (await store.ListSectionsAsync(ct)).FirstOrDefault(s => s.Id == sid) : null;
        var linked = (await store.FindLinkingAsync(page.Id, ct)).Select(p => new GuideRef(p.Id, p.Name, p.Locked)).ToList();
        var staff = IsStaff(viewer);
        var canEdit = !page.Archived && (staff || (!page.Locked && await CanEditAsync(viewer, ct)));

        return new GuidePageView(
            page.Id, page.Name, page.Kind, page.SectionId, section?.Name, page.Locked, page.Archived, page.CurrentVersion,
            version.Body, await DisplayNameAsync(version.MemberId, ct), version.CreatedUtc, canEdit, staff, linked);
    }
}
