
namespace RngHelpdesk.Contracts.Guides;

/// <summary>An OSRS item a guide editor can embed as a picture.</summary>
/// <param name="Linked">The name is a shared name-to-icon link an editor taught, not a wiki item name.</param>
public sealed record GuideItemMatch(int Id, string Name, bool Linked = false);

/// <summary>A shared link from a typed name to an item's icon, taught by an editor.</summary>
public sealed record GuideItemLink(string Name, int ItemId);

public sealed record SaveGuideItemLinkCommand(ulong ActingUserId, string Name, int ItemId);

public sealed record DeleteGuideItemLinkCommand(ulong ActingUserId, string Name);

public sealed record SearchGuideItemsQuery(ulong ActingUserId, string Term);

public sealed record GuideItemSearchView(IReadOnlyList<GuideItemMatch> Items);

/// <summary>Finds OSRS items by name. Returns null when the catalogue cannot be had; never throws.</summary>
public interface IItemCatalog
{
    Task<IReadOnlyList<GuideItemMatch>?> SearchAsync(string term, int max, CancellationToken ct = default);
}
