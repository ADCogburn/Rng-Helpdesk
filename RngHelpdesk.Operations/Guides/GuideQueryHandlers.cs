using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Guides;

public sealed class GetGuidesHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : IQueryHandler<GetGuidesQuery, GuidesView>
{
    public async Task<QueryResult<GuidesView>> Handle(GetGuidesQuery query, CancellationToken cancellationToken = default)
    {
        var access = new GuideAccess(users, store, thresholds);
        if (await access.MemberAsync(query.ActingUserId, cancellationToken) is not { } me)
            return QueryResult<GuidesView>.Fail(GuideAccess.MembersOnlyError);

        var pages = await store.ListPagesAsync(cancellationToken);
        var live = pages.Where(p => p is { Archived: false, Kind: PageKind.Guide }).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var sections = (await store.ListSectionsAsync(cancellationToken)).OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
            .Select(s => new GuideSectionView(
                s.Id, s.Name, live.Where(p => p.SectionId == s.Id).Select(p => new GuideRef(p.Id, p.Name, p.Locked)).ToList()))
            .ToList();

        var staff = GuideAccess.IsStaff(me);
        var archived = staff
            ? pages.Where(p => p.Archived).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(p => new GuideRef(p.Id, p.Name, p.Locked)).ToList()
            : [];
        var min = await access.MinimumRankAsync(cancellationToken);
        var options = me.RunescapeAccounts.Select(a => a.Username).ToList();

        return QueryResult<GuidesView>.Ok(new GuidesView(
            sections, archived, await access.CanEditAsync(me, cancellationToken), staff,
            min?.Rank.Name ?? "", await access.DisplayNameAsync(me.UserId, cancellationToken), options));
    }
}

/// <summary>Every live page's id, name and kind: what the editor's <c>[[</c> suggestions and the reader's link colors use.</summary>
public sealed class GetGuideNamesHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : IQueryHandler<GetGuideNamesQuery, GuideNamesView>
{
    public async Task<QueryResult<GuideNamesView>> Handle(GetGuideNamesQuery query, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(query.ActingUserId, cancellationToken) is null)
            return QueryResult<GuideNamesView>.Fail(GuideAccess.MembersOnlyError);

        var pages = (await store.ListPagesAsync(cancellationToken)).Where(p => !p.Archived)
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(p => new GuideNameItem(p.Id, p.Name, p.Kind)).ToList();
        return QueryResult<GuideNamesView>.Ok(new GuideNamesView(pages));
    }
}

public sealed class GetGuidePageHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : IQueryHandler<GetGuidePageQuery, GuidePageView>
{
    public async Task<QueryResult<GuidePageView>> Handle(GetGuidePageQuery query, CancellationToken cancellationToken = default)
    {
        var access = new GuideAccess(users, store, thresholds);
        if (await access.MemberAsync(query.ActingUserId, cancellationToken) is not { } me)
            return QueryResult<GuidePageView>.Fail(GuideAccess.MembersOnlyError);

        // An archived page is hidden from everyone but staff.
        if (await store.GetPageAsync(query.PageId, cancellationToken) is not { } page || (page.Archived && !GuideAccess.IsStaff(me)))
            return QueryResult<GuidePageView>.NotFound("That page doesn't exist.");

        return QueryResult<GuidePageView>.Ok(await access.ViewAsync(page, me, cancellationToken));
    }
}

public sealed class GetGuideVersionsHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : IQueryHandler<GetGuideVersionsQuery, GuideVersionsView>
{
    public async Task<QueryResult<GuideVersionsView>> Handle(GetGuideVersionsQuery query, CancellationToken cancellationToken = default)
    {
        var access = new GuideAccess(users, store, thresholds);
        if (await access.MemberAsync(query.ActingUserId, cancellationToken) is not { } me)
            return QueryResult<GuideVersionsView>.Fail(GuideAccess.MembersOnlyError);

        if (await store.GetPageAsync(query.PageId, cancellationToken) is not { } page || (page.Archived && !GuideAccess.IsStaff(me)))
            return QueryResult<GuideVersionsView>.NotFound("That page doesn't exist.");

        var views = new List<GuideVersionView>();
        foreach (var v in await store.ListVersionsAsync(page.Id, cancellationToken))
            views.Add(new GuideVersionView(v.Version, await access.DisplayNameAsync(v.MemberId, cancellationToken), v.Summary, v.CreatedUtc));

        return QueryResult<GuideVersionsView>.Ok(new GuideVersionsView(views));
    }
}

public sealed class GetGuideVersionHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : IQueryHandler<GetGuideVersionQuery, GuideVersionBodyView>
{
    public async Task<QueryResult<GuideVersionBodyView>> Handle(GetGuideVersionQuery query, CancellationToken cancellationToken = default)
    {
        var access = new GuideAccess(users, store, thresholds);
        if (await access.MemberAsync(query.ActingUserId, cancellationToken) is not { } me)
            return QueryResult<GuideVersionBodyView>.Fail(GuideAccess.MembersOnlyError);

        if (await store.GetPageAsync(query.PageId, cancellationToken) is not { } page || (page.Archived && !GuideAccess.IsStaff(me))
            || await store.GetVersionAsync(page.Id, query.Version, cancellationToken) is not { } v)
            return QueryResult<GuideVersionBodyView>.NotFound("That version doesn't exist.");

        return QueryResult<GuideVersionBodyView>.Ok(new GuideVersionBodyView(v.Version, v.Body));
    }
}

/// <summary>The minimum editing rank, for the Owner's control.</summary>
public sealed class GetGuideSettingsHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : IQueryHandler<GetGuideSettingsQuery, GuideSettingsView>
{
    public async Task<QueryResult<GuideSettingsView>> Handle(GetGuideSettingsQuery query, CancellationToken cancellationToken = default)
    {
        var access = new GuideAccess(users, store, thresholds);
        if (await access.MemberAsync(query.ActingUserId, cancellationToken) is not { } me || !me.AppRole.HasOwnerAccess())
            return QueryResult<GuideSettingsView>.Fail("Only the Owner can change the guide settings.");

        var min = await access.MinimumRankAsync(cancellationToken);
        return QueryResult<GuideSettingsView>.Ok(new GuideSettingsView(min?.Rank.Id, min?.Rank.Name ?? ""));
    }
}
