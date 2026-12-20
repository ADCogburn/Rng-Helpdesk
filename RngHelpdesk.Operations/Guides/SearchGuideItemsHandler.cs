using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Operations.Common;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Guides;

/// <summary>
/// Item search for the guide editor's "embed pic" button. Any active member may search. Each hit's icon is
/// downloaded into the shared item icon cache if it isn't there yet, so the picture the editor inserts
/// (<c>/public/items/{id}/icon</c>) resolves; a failed download drops that hit rather than failing the search.
/// </summary>
public sealed class SearchGuideItemsHandler(
    IUserSummaryReadStore users, IItemCatalog catalog, IItemIconStore icons, IItemIconFetcher fetcher, IGuideStore guides)
    : IQueryHandler<SearchGuideItemsQuery, GuideItemSearchView>
{
    public const int MinTermLength = 2;
    public const int MaxResults = 8;

    public async Task<QueryResult<GuideItemSearchView>> Handle(SearchGuideItemsQuery query, CancellationToken cancellationToken = default)
    {
        if (await users.GetByIdAsync(query.ActingUserId, cancellationToken) is not { IsActive: true })
            return QueryResult<GuideItemSearchView>.Fail(GuideAccess.MembersOnlyError);

        var term = query.Term.Trim();
        if (term.Length < MinTermLength)
            return QueryResult<GuideItemSearchView>.Ok(new GuideItemSearchView([]));

        // Taught links come first; they live in our own database, so they still answer when the wiki is down.
        var links = (await guides.FindItemLinksAsync(term, MaxResults, cancellationToken))
            .Select(l => new GuideItemMatch(l.ItemId, l.Name, Linked: true)).ToList();

        var found = await catalog.SearchAsync(term, MaxResults, cancellationToken);
        if (found is null && links.Count == 0)
            return QueryResult<GuideItemSearchView>.Fail("Item search is unavailable right now. Try again soon.");

        found = links.Concat((found ?? []).Where(f => !links.Any(l => l.Id == f.Id && string.Equals(l.Name, f.Name, StringComparison.OrdinalIgnoreCase)))).ToList();

        // One at a time: the icon store shares a scoped DbContext, which isn't thread-safe.
        var withIcons = new List<GuideItemMatch>();
        foreach (var item in found.Take(MaxResults))
            if (await EnsureIconAsync(item, cancellationToken))
                withIcons.Add(item);

        return QueryResult<GuideItemSearchView>.Ok(new GuideItemSearchView(withIcons));
    }

    private async Task<bool> EnsureIconAsync(GuideItemMatch item, CancellationToken ct)
    {
        try
        {
            if (await icons.ExistsAsync(item.Id, ct))
                return true;

            if (await fetcher.FetchAsync(item.Id, item.Name, ct) is not { } icon)
                return false;

            await icons.SaveAsync(item.Id, icon, ct);
            return true;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return false;
        }
    }
}
