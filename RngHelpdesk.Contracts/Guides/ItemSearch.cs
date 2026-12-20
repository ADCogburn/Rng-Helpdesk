
namespace RngHelpdesk.Contracts.Guides;

/// <summary>An OSRS item a guide editor can embed as a picture.</summary>
public sealed record GuideItemMatch(int Id, string Name);

public sealed record SearchGuideItemsQuery(ulong ActingUserId, string Term);

public sealed record GuideItemSearchView(IReadOnlyList<GuideItemMatch> Items);

/// <summary>Finds OSRS items by name. Returns null when the catalogue cannot be had; never throws.</summary>
public interface IItemCatalog
{
    Task<IReadOnlyList<GuideItemMatch>?> SearchAsync(string term, int max, CancellationToken ct = default);
}
