using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Infrastructure.Persistence.Dink;
using RngHelpdesk.Infrastructure.Persistence.Guides;
using RngHelpdesk.Operations.Guides;

namespace RngHelpdesk.Operations.Tests.Guides;

public class SearchGuideItemsTests
{
    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryBigDropStore _icons = new();
    private readonly FakeCatalog _catalog = new();
    private readonly FakeFetcher _fetcher = new();
    private readonly InMemoryGuideStore _guides = new();

    private sealed class FakeCatalog : IItemCatalog
    {
        public IReadOnlyList<GuideItemMatch>? Result { get; set; } = [];

        public Task<IReadOnlyList<GuideItemMatch>?> SearchAsync(string term, int max, CancellationToken ct = default) =>
            Task.FromResult(Result);
    }

    private sealed class FakeFetcher : IItemIconFetcher
    {
        public HashSet<int> Failing { get; } = [];
        public List<int> Fetched { get; } = [];

        public Task<ItemIcon?> FetchAsync(int itemId, string itemName, CancellationToken ct = default)
        {
            Fetched.Add(itemId);
            return Task.FromResult<ItemIcon?>(Failing.Contains(itemId) ? null : new ItemIcon([1], "image/png"));
        }
    }

    private SearchGuideItemsHandler Handler() => new(_fixture.UserSummaryProjection, _catalog, _icons, _fetcher, _guides);

    private async Task<ulong> MemberAsync()
    {
        const ulong id = 1;
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new(id, "d1"), [new("rsn1")]);
        return id;
    }

    [Fact]
    public async Task Search_ReturnsHitsAndStoresMissingIcons()
    {
        _catalog.Result = [new(4587, "Dragon scimitar")];

        var result = await Handler().Handle(new SearchGuideItemsQuery(await MemberAsync(), "dragon sci"));

        Assert.True(result.Success);
        Assert.Equal(4587, Assert.Single(result.Value!.Items).Id);
        Assert.True(await _icons.ExistsAsync(4587));
    }

    [Fact]
    public async Task Search_DoesNotDownloadAnIconAlreadyStored()
    {
        _catalog.Result = [new(4587, "Dragon scimitar")];
        await _icons.SaveAsync(4587, new ItemIcon([9], "image/png"));

        await Handler().Handle(new SearchGuideItemsQuery(await MemberAsync(), "dragon sci"));

        Assert.Empty(_fetcher.Fetched);
    }

    [Fact]
    public async Task Search_DropsAHitWhoseIconCannotBeDownloaded()
    {
        _catalog.Result = [new(1, "Good"), new(2, "Bad")];
        _fetcher.Failing.Add(2);

        var result = await Handler().Handle(new SearchGuideItemsQuery(await MemberAsync(), "go"));

        Assert.Equal([1], result.Value!.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Search_FailsWhenTheCatalogIsUnavailable()
    {
        _catalog.Result = null;

        var result = await Handler().Handle(new SearchGuideItemsQuery(await MemberAsync(), "whip"));

        Assert.False(result.Success);
    }

    [Fact]
    public async Task Search_ShortTermReturnsNothingWithoutCallingOut()
    {
        _catalog.Result = null;

        var result = await Handler().Handle(new SearchGuideItemsQuery(await MemberAsync(), "a"));

        Assert.True(result.Success);
        Assert.Empty(result.Value!.Items);
    }

    [Fact]
    public async Task Search_RefusesNonMembers()
    {
        var result = await Handler().Handle(new SearchGuideItemsQuery(999, "whip"));

        Assert.False(result.Success);
    }

    [Fact]
    public async Task Search_PutsTaughtLinksFirstAndAnswersWhileTheCatalogIsDown()
    {
        _catalog.Result = null;
        await _icons.SaveAsync(77, new ItemIcon([1], "image/png"));
        await _guides.SaveItemLinkAsync("Dharoks Greataxe", 77, 1, DateTimeOffset.UnixEpoch);

        var result = await Handler().Handle(new SearchGuideItemsQuery(await MemberAsync(), "dharoks g"));

        var hit = Assert.Single(result.Value!.Items);
        Assert.Equal(new GuideItemMatch(77, "Dharoks Greataxe", true), hit);
    }

    [Fact]
    public void Catalog_ParsesMappingAndRanksPrefixMatchesFirst()
    {
        var items = WikiItemCatalog.Parse("""[{"id":4587,"name":"Dragon scimitar","icon":"x.png"},{"id":1,"name":"Rune dragon bolts"},{"id":2,"name":"Dragon dagger"},{"name":"no id"}]""");

        var hits = WikiItemCatalog.Match(items, "dragon", 10);

        Assert.Equal(["Dragon dagger", "Dragon scimitar", "Rune dragon bolts"], hits.Select(h => h.Name));
    }
}
