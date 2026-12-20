namespace RngHelpdesk.Contracts.Guides;

public enum PageKind
{
    Guide,
    Concept
}

public sealed record GuideSection(int Id, string Name, int SortOrder);

/// <summary>A wiki page without its text. A concept has no section.</summary>
public sealed record GuidePage(
    long Id,
    string Name,
    PageKind Kind,
    int? SectionId,
    bool Locked,
    bool Archived,
    int CurrentVersion,
    DateTimeOffset CreatedUtc);

public sealed record GuideVersion(long PageId, int Version, string Body, ulong MemberId, string? Summary, DateTimeOffset CreatedUtc);

public static class GuideLimits
{
    public const int MaxNameLength = 100;
    public const int MaxSectionNameLength = 50;
    public const int MaxBodyLength = 100_000;
    public const int MaxSummaryLength = 200;
    public const int MaxItemLinkNameLength = 100;
}

public interface IGuideStore
{
    Task<IReadOnlyList<GuideSection>> ListSectionsAsync(CancellationToken ct = default);
    /// <summary>Adds a section at the end; null when the name is taken (ignoring case).</summary>
    Task<GuideSection?> CreateSectionAsync(string name, CancellationToken ct = default);
    /// <summary>False when missing or when another section already has the name.</summary>
    Task<bool> RenameSectionAsync(int id, string name, CancellationToken ct = default);
    Task ReorderSectionsAsync(IReadOnlyList<int> orderedIds, CancellationToken ct = default);
    /// <summary>Deletes only an empty section (no pages at all, archived ones included).</summary>
    Task<bool> DeleteSectionIfEmptyAsync(int id, CancellationToken ct = default);

    Task<GuidePage?> GetPageAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<GuidePage>> ListPagesAsync(CancellationToken ct = default);
    /// <summary>Creates the page with its first version; null when the name is taken (ignoring case, archived pages included).</summary>
    Task<GuidePage?> CreatePageAsync(string name, PageKind kind, int? sectionId, string body, ulong memberId, string? summary, DateTimeOffset now, CancellationToken ct = default);
    /// <summary>
    /// Appends a version and moves the page to <paramref name="sectionId"/> when it started from
    /// <paramref name="baseVersion"/>; the new version number, or null when the page moved on.
    /// </summary>
    Task<int?> TryAddVersionAsync(long pageId, int baseVersion, string body, int? sectionId, ulong memberId, string? summary, DateTimeOffset now, CancellationToken ct = default);
    Task<GuideVersion?> GetVersionAsync(long pageId, int version, CancellationToken ct = default);
    /// <summary>Every version, newest first.</summary>
    Task<IReadOnlyList<GuideVersion>> ListVersionsAsync(long pageId, CancellationToken ct = default);
    Task SetLockedAsync(long pageId, bool locked, CancellationToken ct = default);
    Task SetArchivedAsync(long pageId, bool archived, CancellationToken ct = default);
    /// <summary>Live pages whose current text links to the page, by <c>[[ ]]</c> name or by markdown link.</summary>
    Task<IReadOnlyList<GuidePage>> FindLinkingAsync(long pageId, CancellationToken ct = default);

    /// <summary>The point rank id members need to edit; null until the Owner sets one.</summary>
    Task<int?> GetMinimumRankIdAsync(CancellationToken ct = default);
    Task SetMinimumRankIdAsync(int rankId, ulong setBy, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Taught name-to-icon links whose name contains the term (ignoring case), name matches starting with it first.</summary>
    Task<IReadOnlyList<GuideItemLink>> FindItemLinksAsync(string term, int max, CancellationToken ct = default);
    /// <summary>Adds the link, or points an existing one (same name ignoring case) at another item.</summary>
    Task SaveItemLinkAsync(string name, int itemId, ulong memberId, DateTimeOffset now, CancellationToken ct = default);
    /// <summary>False when no link has that name.</summary>
    Task<bool> DeleteItemLinkAsync(string name, CancellationToken ct = default);

    Task<string?> GetDisplayNameAsync(ulong memberId, CancellationToken ct = default);
    Task SetDisplayNameAsync(ulong memberId, string name, CancellationToken ct = default);
}

public sealed record GuideRef(long Id, string Name, bool Locked);

/// <summary>A live page the editor can link to and the reader can resolve a <c>[[ ]]</c> link against.</summary>
public sealed record GuideNameItem(long Id, string Name, PageKind Kind);

public sealed record GuideNamesView(IReadOnlyList<GuideNameItem> Pages);

public sealed record GuideSectionView(int Id, string Name, IReadOnlyList<GuideRef> Guides);

/// <param name="CanEdit">The viewer may create and edit pages.</param>
/// <param name="CanAdmin">The viewer is staff: sections, lock, archive.</param>
public sealed record GuidesView(
    IReadOnlyList<GuideSectionView> Sections,
    IReadOnlyList<GuideRef> Archived,
    bool CanEdit,
    bool CanAdmin,
    string MinimumRankName,
    string DisplayName,
    IReadOnlyList<string> DisplayNameOptions);

public sealed record GuidePageView(
    long Id,
    string Name,
    PageKind Kind,
    int? SectionId,
    string? SectionName,
    bool Locked,
    bool Archived,
    int Version,
    string Body,
    string Author,
    DateTimeOffset EditedUtc,
    bool CanEdit,
    bool CanAdmin,
    IReadOnlyList<GuideRef> LinkedFrom);

public sealed record GuideVersionView(int Version, string Author, string? Summary, DateTimeOffset CreatedUtc);

public sealed record GuideVersionsView(IReadOnlyList<GuideVersionView> Versions);

public sealed record GuideVersionBodyView(int Version, string Body);

public sealed record GuideSettingsView(int? MinimumRankId, string MinimumRankName);

public sealed record GetGuidesQuery(ulong ActingUserId);
public sealed record GetGuidePageQuery(ulong ActingUserId, long PageId);
public sealed record GetGuideVersionsQuery(ulong ActingUserId, long PageId);
public sealed record GetGuideVersionQuery(ulong ActingUserId, long PageId, int Version);
public sealed record GetGuideNamesQuery(ulong ActingUserId);
public sealed record GetGuideSettingsQuery(ulong ActingUserId);

public sealed record CreateGuidePageCommand(ulong ActingUserId, string Name, PageKind Kind, int? SectionId, string Body, string? Summary);
/// <summary>A save that started from <paramref name="BaseVersion"/>; <paramref name="SectionId"/> moves a guide.</summary>
public sealed record SaveGuidePageCommand(ulong ActingUserId, long PageId, int BaseVersion, string Body, int? SectionId, string? Summary);
public sealed record RevertGuidePageCommand(ulong ActingUserId, long PageId, int BaseVersion, int ToVersion);
public sealed record SetGuideLockedCommand(ulong ActingUserId, long PageId, bool Locked);
public sealed record SetGuideArchivedCommand(ulong ActingUserId, long PageId, bool Archived);
public sealed record CreateGuideSectionCommand(ulong ActingUserId, string Name);
public sealed record RenameGuideSectionCommand(ulong ActingUserId, int SectionId, string Name);
public sealed record ReorderGuideSectionsCommand(ulong ActingUserId, IReadOnlyList<int> SectionIds);
public sealed record DeleteGuideSectionCommand(ulong ActingUserId, int SectionId);
public sealed record SetGuideMinimumRankCommand(ulong ActingUserId, int RankId);
public sealed record SetDisplayNameCommand(ulong ActingUserId, string Name);
