using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Infrastructure.Persistence.Dink;
using RngHelpdesk.Operations.Dink;
using RngHelpdesk.Operations.Public;

namespace RngHelpdesk.Operations.Tests.Public;

public class ClogHiscoresTests
{
    private static readonly DateTimeOffset Dec15 = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Dec2 = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubFetcher(IReadOnlyList<ClogRarity>? result) : IClogRarityFetcher
    {
        public Task<IReadOnlyList<ClogRarity>?> FetchAsync(CancellationToken ct = default) => Task.FromResult(result);
    }

    private static DinkRequestLogEntry Clog(DateTimeOffset at, string rsn, int? id, string? name, string? dropper = null, bool accepted = true)
        => new(at, "COLLECTION", rsn, "h", accepted, accepted ? "Relayed" : "Rejected", "", null,
            "{\"type\":\"COLLECTION\",\"extra\":{" + string.Join(',', new[]
            {
                id is null ? null : $"\"itemId\":{id}",
                name is null ? null : $"\"itemName\":\"{name}\"",
                dropper is null ? null : $"\"dropperName\":\"{dropper}\""
            }.Where(x => x is not null)) + "}}");

    private static (GetPublicClogHiscoresHandler Handler, InMemoryDinkIngestStore Log) Setup()
    {
        var log = new InMemoryDinkIngestStore();
        var rarity = new InMemoryClogRarityStore();
        rarity.ReplaceAllAsync(
        [
            new(1, "Common", "Misc", 40), new(2, "Rare", "Misc", 2.5), new(3, "Rarer", "Misc", 0.4), new(4, "Mid", "Misc", 10)
        ], Dec15).Wait();
        var drops = new InMemoryBigDropStore();
        return (new(log, rarity, drops, new OperationsTestFixture().UserSummaryProjection, new FixedClock(Dec15)), log);
    }

    [Fact]
    public async Task RanksByRarestItem_OneEntryPerMember_TopThree_RejectedAndOtherMonthsExcluded()
    {
        var (handler, log) = Setup();
        log.Entries.Add(Clog(Dec2, "A", 1, "Common"));
        log.Entries.Add(Clog(Dec2, "B", 2, "Rare", "Vorkath"));
        log.Entries.Add(Clog(Dec2.AddHours(1), "B", 4, "Mid"));
        log.Entries.Add(Clog(Dec2, "C", 4, "Mid"));
        log.Entries.Add(Clog(Dec2, "D", 3, "Rarer", accepted: false));
        log.Entries.Add(Clog(new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero), "E", 3, "Rarer"));
        log.Entries.Add(Clog(Dec2, "F", 1, "Common"));

        var result = await handler.Handle(new GetPublicClogHiscoresQuery());

        Assert.Equal(["B", "C", "A"], result.Value!.Entries.Select(e => e.RunescapeUsername));
        Assert.Equal("Vorkath", result.Value.Entries[0].Source);
        Assert.Equal(2.5, result.Value.Entries[0].CompletionPercent);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), result.Value.MonthStartUtc);
    }

    [Fact]
    public async Task TieGoesToTheEarlierLog()
    {
        var (handler, log) = Setup();
        log.Entries.Add(Clog(Dec2.AddHours(5), "Late", 2, "Rare"));
        log.Entries.Add(Clog(Dec2, "Early", 2, "Rare"));

        var result = await handler.Handle(new GetPublicClogHiscoresQuery());

        Assert.Equal(["Early", "Late"], result.Value!.Entries.Select(e => e.RunescapeUsername));
    }

    [Fact]
    public async Task UnknownItemsAreSkipped_MissingOrWrongIdFallsBackToName()
    {
        var (handler, log) = Setup();
        log.Entries.Add(Clog(Dec2, "Unknown", 999, "Not in the file"));
        log.Entries.Add(Clog(Dec2, "NoId", null, "rarer"));
        log.Entries.Add(Clog(Dec2, "WrongId", 999, "Rare"));
        log.Entries.Add(Clog(Dec2, "Nothing", null, null));

        var result = await handler.Handle(new GetPublicClogHiscoresQuery());

        Assert.Equal(["NoId", "WrongId"], result.Value!.Entries.Select(e => e.RunescapeUsername));
        Assert.Equal([3, 2], result.Value.Entries.Select(e => e.ItemId));
    }

    [Fact]
    public async Task NothingThisMonth_IsEmpty()
    {
        var (handler, _) = Setup();
        Assert.Empty((await handler.Handle(new GetPublicClogHiscoresQuery())).Value!.Entries);
    }

    [Fact]
    public void ParsesTheRarityFile_SkippingMalformedEntries()
    {
        var items = ClogRarityJson.Parse("""
            {"1249":{"name":"Dragon spear","tabs":["Miscellaneous"],"comp":48.5},
             "2366":{"name":"Shield left half","tabs":[],"comp":53},
             "x":{"name":"Bad id","tabs":[],"comp":1},
             "5":{"tabs":[],"comp":1},
             "6":{"name":"No comp","tabs":[]}}
            """);

        Assert.Equal([1249, 2366], items.Select(i => i.ItemId));
        Assert.Equal(new ClogRarity(1249, "Dragon spear", "Miscellaneous", 48.5), items[0]);
        Assert.Equal("", items[1].Tab);
        Assert.Throws<System.Text.Json.JsonException>(() => ClogRarityJson.Parse("[]"));
    }

    [Fact]
    public async Task Refresher_FetchesWhenEmptyOrOld_KeepsDataWhenFetchFails_SkipsWhenFresh()
    {
        var store = new InMemoryClogRarityStore();
        var data = new List<ClogRarity> { new(1, "A", "T", 1) };

        Assert.False(await new ClogRarityRefresher(store, new StubFetcher(null), new FixedClock(Dec15)).RefreshIfDueAsync());
        Assert.Empty(store.Items);

        Assert.True(await new ClogRarityRefresher(store, new StubFetcher(data), new FixedClock(Dec15)).RefreshIfDueAsync());
        Assert.Single(store.Items);

        var other = new List<ClogRarity> { new(2, "B", "T", 2), new(3, "C", "T", 3) };
        Assert.False(await new ClogRarityRefresher(store, new StubFetcher(other), new FixedClock(Dec15.AddDays(6))).RefreshIfDueAsync());
        Assert.False(await new ClogRarityRefresher(store, new StubFetcher(null), new FixedClock(Dec15.AddDays(8))).RefreshIfDueAsync());
        Assert.Single(store.Items);
        Assert.True(await new ClogRarityRefresher(store, new StubFetcher(other), new FixedClock(Dec15.AddDays(8))).RefreshIfDueAsync());
        Assert.Equal(2, store.Items.Count);
    }
}
