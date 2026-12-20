using RngHelpdesk.Contracts.Guides;

namespace RngHelpdesk.Infrastructure.Persistence.Guides;

/// <summary>For tests.</summary>
public sealed class InMemoryGuideStore : IGuideStore
{
    private readonly List<GuideSection> _sections = [];
    private readonly Dictionary<long, GuidePage> _pages = [];
    private readonly List<GuideVersion> _versions = [];
    private readonly Dictionary<ulong, string> _names = [];
    private int _nextSection = 1;
    private long _nextPage = 1;
    private int? _minimumRankId;
    private readonly Dictionary<string, GuideItemLink> _itemLinks = [];

    private static string Key(string name) => name.Trim().ToLowerInvariant();

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    public Task<IReadOnlyList<GuideSection>> ListSectionsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<GuideSection>>(_sections.OrderBy(s => s.SortOrder).ToList());

    public Task<GuideSection?> CreateSectionAsync(string name, CancellationToken ct = default)
    {
        if (_sections.Any(s => Same(s.Name, name)))
            return Task.FromResult<GuideSection?>(null);

        var section = new GuideSection(_nextSection++, name, _sections.Count);
        _sections.Add(section);
        return Task.FromResult<GuideSection?>(section);
    }

    public Task<bool> RenameSectionAsync(int id, string name, CancellationToken ct = default)
    {
        var i = _sections.FindIndex(s => s.Id == id);
        if (i < 0 || _sections.Any(s => s.Id != id && Same(s.Name, name)))
            return Task.FromResult(false);

        _sections[i] = _sections[i] with { Name = name };
        return Task.FromResult(true);
    }

    public Task ReorderSectionsAsync(IReadOnlyList<int> orderedIds, CancellationToken ct = default)
    {
        for (var i = 0; i < orderedIds.Count; i++)
        {
            var at = _sections.FindIndex(s => s.Id == orderedIds[i]);
            _sections[at] = _sections[at] with { SortOrder = i };
        }

        return Task.CompletedTask;
    }

    public Task<bool> DeleteSectionIfEmptyAsync(int id, CancellationToken ct = default)
    {
        if (_pages.Values.Any(p => p.SectionId == id))
            return Task.FromResult(false);

        return Task.FromResult(_sections.RemoveAll(s => s.Id == id) == 1);
    }

    public Task<GuidePage?> GetPageAsync(long id, CancellationToken ct = default) =>
        Task.FromResult(_pages.GetValueOrDefault(id));

    public Task<IReadOnlyList<GuidePage>> ListPagesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<GuidePage>>(_pages.Values.ToList());

    public Task<GuidePage?> CreatePageAsync(
        string name, PageKind kind, int? sectionId, string body, ulong memberId, string? summary, DateTimeOffset now, CancellationToken ct = default)
    {
        if (_pages.Values.Any(p => Same(p.Name, name)))
            return Task.FromResult<GuidePage?>(null);

        var page = new GuidePage(_nextPage++, name, kind, sectionId, false, false, 1, now);
        _pages[page.Id] = page;
        _versions.Add(new GuideVersion(page.Id, 1, body, memberId, summary, now));
        return Task.FromResult<GuidePage?>(page);
    }

    public Task<int?> TryAddVersionAsync(
        long pageId, int baseVersion, string body, int? sectionId, ulong memberId, string? summary, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!_pages.TryGetValue(pageId, out var page) || page.CurrentVersion != baseVersion)
            return Task.FromResult<int?>(null);

        var next = baseVersion + 1;
        _pages[pageId] = page with { CurrentVersion = next, SectionId = sectionId };
        _versions.Add(new GuideVersion(pageId, next, body, memberId, summary, now));
        return Task.FromResult<int?>(next);
    }

    public Task<GuideVersion?> GetVersionAsync(long pageId, int version, CancellationToken ct = default) =>
        Task.FromResult(_versions.FirstOrDefault(v => v.PageId == pageId && v.Version == version));

    public Task<IReadOnlyList<GuideVersion>> ListVersionsAsync(long pageId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<GuideVersion>>(_versions.Where(v => v.PageId == pageId).OrderByDescending(v => v.Version).ToList());

    public Task SetLockedAsync(long pageId, bool locked, CancellationToken ct = default)
    {
        _pages[pageId] = _pages[pageId] with { Locked = locked };
        return Task.CompletedTask;
    }

    public Task SetArchivedAsync(long pageId, bool archived, CancellationToken ct = default)
    {
        _pages[pageId] = _pages[pageId] with { Archived = archived };
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<GuidePage>> FindLinkingAsync(long pageId, CancellationToken ct = default)
    {
        var marker = $"](/guides/{pageId})";
        var name = GuideLinks.Normalize(_pages[pageId].Name);
        var found = _pages.Values
            .Where(p => !p.Archived && p.Id != pageId && _versions.First(v => v.PageId == p.Id && v.Version == p.CurrentVersion).Body is var body
                        && (body.Contains(marker) || GuideLinks.Extract(body).Contains(name)))
            .OrderBy(p => p.Name).ToList();
        return Task.FromResult<IReadOnlyList<GuidePage>>(found);
    }

    public Task<int?> GetMinimumRankIdAsync(CancellationToken ct = default) => Task.FromResult(_minimumRankId);

    public Task SetMinimumRankIdAsync(int rankId, ulong setBy, DateTimeOffset now, CancellationToken ct = default)
    {
        _minimumRankId = rankId;
        return Task.CompletedTask;
    }

    public Task<string?> GetDisplayNameAsync(ulong memberId, CancellationToken ct = default) =>
        Task.FromResult(_names.GetValueOrDefault(memberId));

    public Task SetDisplayNameAsync(ulong memberId, string name, CancellationToken ct = default)
    {
        _names[memberId] = name;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<GuideItemLink>> FindItemLinksAsync(string term, int max, CancellationToken ct = default)
    {
        var q = Key(term);
        var found = _itemLinks.Values.Where(l => Key(l.Name).Contains(q))
            .OrderByDescending(l => Key(l.Name).StartsWith(q)).ThenBy(l => l.Name).Take(max).ToList();
        return Task.FromResult<IReadOnlyList<GuideItemLink>>(found);
    }

    public Task SaveItemLinkAsync(string name, int itemId, ulong memberId, DateTimeOffset now, CancellationToken ct = default)
    {
        _itemLinks[Key(name)] = new GuideItemLink(name.Trim(), itemId);
        return Task.CompletedTask;
    }

    public Task<bool> DeleteItemLinkAsync(string name, CancellationToken ct = default) =>
        Task.FromResult(_itemLinks.Remove(Key(name)));
}
