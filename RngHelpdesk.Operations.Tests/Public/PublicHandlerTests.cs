using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Operations.Public;

namespace RngHelpdesk.Operations.Tests.Public;

public class PublicHandlerTests
{
    private readonly OperationsTestFixture _fixture = new();

    private async Task<User> CreateMemberAsync(ulong discordId, string? rsn, int points = 0, bool active = true)
    {
        var accounts = rsn is null ? [] : new[] { new RunescapeAccount(rsn) };
        var user = await _fixture.CreateAndDispatchUserAsync(
            TestUsers.DefaultActingUserId,
            TestUsers.ValidDiscordAccount(discordId, $"discord{discordId}"),
            accounts);

        if (points > 0)
            user.AddClanPoints(TestUsers.DefaultActingUserId, points, "test");
        if (!active)
            user.Deactivate(TestUsers.DefaultActingUserId);

        if (points > 0 || !active)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRepository.SaveAsync(user));

        return user;
    }

    // -- Big drops --

    [Fact]
    public async Task BigDrops_ReturnsLatestThree_NewestFirst_WithRankAndIconFlag()
    {
        await CreateMemberAsync(10, "Zezima");
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        var t = DateTimeOffset.UtcNow;
        for (var i = 1; i <= 4; i++)
            await store.AddAsync([new RngHelpdesk.Contracts.Dink.NewBigDrop(t.AddMinutes(i), "Zezima", i, $"Item {i}", 1, 2_000_000, "Zulrah")]);
        await store.SaveAsync(4, new RngHelpdesk.Contracts.Dink.ItemIcon([1], "image/png"));

        var result = await new GetPublicBigDropsHandler(store, store, _fixture.UserSummaryProjection).Handle(new GetPublicBigDropsQuery());

        Assert.True(result.Success);
        Assert.Equal(["Item 4", "Item 3", "Item 2"], result.Value!.Drops.Select(d => d.ItemName));
        Assert.True(result.Value.Drops[0].HasIcon);
        Assert.False(result.Value.Drops[1].HasIcon);
        Assert.NotNull(result.Value.Drops[0].Rank);
    }

    [Fact]
    public async Task BigDrops_NoDrops_IsEmpty()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();

        var result = await new GetPublicBigDropsHandler(store, store, _fixture.UserSummaryProjection).Handle(new GetPublicBigDropsQuery());

        Assert.Empty(result.Value!.Drops);
    }

    [Fact]
    public async Task BigDrops_UnlinkedMember_HasNoRank()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        await store.AddAsync([new RngHelpdesk.Contracts.Dink.NewBigDrop(DateTimeOffset.UtcNow, "Gone", 1, "A", 1, 2_000_000, null)]);

        var result = await new GetPublicBigDropsHandler(store, store, _fixture.UserSummaryProjection).Handle(new GetPublicBigDropsQuery());

        Assert.Null(Assert.Single(result.Value!.Drops).Rank);
    }

    // -- Loot hiscores --

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly DateTimeOffset Dec15 = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private GetPublicLootHiscoresHandler Hiscores(Infrastructure.Persistence.Dink.InMemoryBigDropStore s)
        => new(s, s, _fixture.UserSummaryProjection, new FixedClock(Dec15));

    private static RngHelpdesk.Contracts.Dink.NewBigDrop Drop(DateTimeOffset at, string rsn, long price, int qty = 1)
        => new(at, rsn, 1, "Item", qty, price, null);

    [Fact]
    public async Task LootHiscores_RanksByValue_OneEntryPerMember_TopThree()
    {
        await CreateMemberAsync(20, "Alpha");
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        var t = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
        await store.AddAsync([
            Drop(t, "Alpha", 5_000_000), Drop(t.AddDays(1), "Alpha", 9_000_000),
            Drop(t, "Bravo", 4_000_000), Drop(t, "Charlie", 3_000_000), Drop(t, "Delta", 2_000_000, 1)]);

        var result = await Hiscores(store).Handle(new GetPublicLootHiscoresQuery());

        Assert.Equal(["Alpha", "Bravo", "Charlie"], result.Value!.Entries.Select(e => e.RunescapeUsername));
        Assert.Equal(9_000_000, result.Value.Entries[0].PriceEach);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), result.Value.MonthStartUtc);
    }

    [Fact]
    public async Task LootHiscores_StackValueCountsQuantity_TieGoesToEarlierDrop()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        var t = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
        await store.AddAsync([Drop(t.AddHours(2), "Late", 2_000_000), Drop(t, "Early", 1_000_000, 2), Drop(t, "Big", 1_000_000, 5)]);

        var result = await Hiscores(store).Handle(new GetPublicLootHiscoresQuery());

        Assert.Equal(["Big", "Early", "Late"], result.Value!.Entries.Select(e => e.RunescapeUsername));
    }

    [Fact]
    public async Task LootHiscores_MonthBoundary_UsesCalendarMonthUtc()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        await store.AddAsync([
            Drop(new DateTimeOffset(2026, 11, 30, 23, 59, 59, TimeSpan.Zero), "Old", 50_000_000),
            Drop(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), "New", 1_000_000),
            Drop(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), "Next", 50_000_000)]);

        var result = await Hiscores(store).Handle(new GetPublicLootHiscoresQuery());

        Assert.Equal("New", Assert.Single(result.Value!.Entries).RunescapeUsername);
    }

    [Fact]
    public async Task LootHiscores_NothingThisMonth_IsEmpty()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        await store.AddAsync([Drop(new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero), "Old", 5_000_000)]);

        Assert.Empty((await Hiscores(store).Handle(new GetPublicLootHiscoresQuery())).Value!.Entries);
    }

    // -- Death hiscores --

    private sealed class StubNpcImageFetcher : RngHelpdesk.Contracts.Dink.INpcImageFetcher
    {
        public List<string> Fetched { get; } = [];

        public Task<RngHelpdesk.Contracts.Dink.NpcImage?> FetchAsync(string npcName, CancellationToken ct = default)
        {
            Fetched.Add(npcName);
            return Task.FromResult<RngHelpdesk.Contracts.Dink.NpcImage?>(new([1], "image/png"));
        }
    }

    private static RngHelpdesk.Contracts.Dink.DinkRequestLogEntry Death(
        DateTimeOffset at, string rsn, string? killer = null, long npcId = 0, bool pvp = false, bool accepted = true)
        => new(at, "DEATH", rsn, "h", accepted, accepted ? "Relayed" : "Rejected", "", null,
            "{\"type\":\"DEATH\",\"extra\":{\"isPvp\":" + (pvp ? "true" : "false")
            + (killer is null ? "" : ",\"killerName\":\"" + killer + "\"") + ",\"killerNpcId\":" + npcId + "}}");

    private (GetPublicDeathHiscoresHandler Handler, Infrastructure.Persistence.Dink.InMemoryDinkIngestStore Log,
        Infrastructure.Persistence.Dink.InMemoryNpcImageStore Images, StubNpcImageFetcher Fetcher) DeathHiscores()
    {
        var log = new Infrastructure.Persistence.Dink.InMemoryDinkIngestStore();
        var images = new Infrastructure.Persistence.Dink.InMemoryNpcImageStore();
        var fetcher = new StubNpcImageFetcher();
        return (new(log, images, fetcher, _fixture.UserSummaryProjection, new FixedClock(Dec15)), log, images, fetcher);
    }

    private static readonly DateTimeOffset Dec2 = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeathHiscores_RanksByCount_TopFive_RejectedAndOtherMonthsExcluded()
    {
        var (handler, log, _, _) = DeathHiscores();

        foreach (var (rsn, n) in new[] { ("A", 6), ("B", 5), ("C", 4), ("D", 3), ("E", 2), ("F", 1) })
            for (var i = 0; i < n; i++)
                log.Entries.Add(Death(Dec2.AddHours(i), rsn));

        log.Entries.Add(Death(Dec2, "F", accepted: false));
        log.Entries.Add(Death(Dec2, "F", accepted: false));
        log.Entries.Add(Death(new DateTimeOffset(2026, 11, 30, 23, 59, 59, TimeSpan.Zero), "F"));
        log.Entries.Add(Death(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), "F"));

        var result = await handler.Handle(new GetPublicDeathHiscoresQuery());

        Assert.Equal(["A", "B", "C", "D", "E"], result.Value!.Entries.Select(e => e.RunescapeUsername));
        Assert.Equal([6, 5, 4, 3, 2], result.Value.Entries.Select(e => e.Deaths));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), result.Value.MonthStartUtc);
    }

    [Fact]
    public async Task DeathHiscores_TieGoesToWhoReachedTheCountFirst()
    {
        var (handler, log, _, _) = DeathHiscores();
        log.Entries.Add(Death(Dec2, "Late"));
        log.Entries.Add(Death(Dec2.AddHours(5), "Late"));
        log.Entries.Add(Death(Dec2.AddHours(1), "Early"));
        log.Entries.Add(Death(Dec2.AddHours(2), "Early"));

        var result = await handler.Handle(new GetPublicDeathHiscoresQuery());

        Assert.Equal(["Early", "Late"], result.Value!.Entries.Select(e => e.RunescapeUsername));
    }

    [Fact]
    public async Task DeathHiscores_MultipleRsnsOfOneMemberAddUp()
    {
        await _fixture.CreateAndDispatchUserAsync(
            TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(30, "discord30"),
            new[] { new RunescapeAccount("Main"), new RunescapeAccount("Alt") });
        await CreateMemberAsync(31, "Other");
        var (handler, log, _, _) = DeathHiscores();
        log.Entries.Add(Death(Dec2, "Main"));
        log.Entries.Add(Death(Dec2.AddHours(1), "Alt"));
        log.Entries.Add(Death(Dec2, "Other"));

        var result = await handler.Handle(new GetPublicDeathHiscoresQuery());

        var top = result.Value!.Entries[0];
        Assert.Equal(2, top.Deaths);
        Assert.Equal(2, result.Value.Entries.Count);
    }

    [Fact]
    public async Task DeathHiscores_NothingThisMonth_IsEmpty()
    {
        var (handler, log, _, _) = DeathHiscores();
        log.Entries.Add(Death(new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero), "Old"));

        Assert.Empty((await handler.Handle(new GetPublicDeathHiscoresQuery())).Value!.Entries);
    }

    [Fact]
    public async Task DeathHiscores_TopKiller_MostFrequentNpcWins()
    {
        var (handler, log, _, _) = DeathHiscores();

        for (var i = 0; i < 100; i++)
            log.Entries.Add(i < 60
                ? Death(Dec2.AddMinutes(i), "A", "Vorkath", 8061)
                : Death(Dec2.AddMinutes(i), "A", "Zulrah", 2042));

        var killer = (await handler.Handle(new GetPublicDeathHiscoresQuery())).Value!.Entries[0].TopKiller;

        Assert.Equal("Vorkath", killer!.Name);
        Assert.Equal(60, killer.Deaths);
    }

    [Fact]
    public async Task DeathHiscores_TopKiller_PvpIsPeteKayer()
    {
        var (handler, log, _, _) = DeathHiscores();
        log.Entries.Add(Death(Dec2, "A", "SomePlayer", pvp: true));
        log.Entries.Add(Death(Dec2.AddHours(1), "A", "OtherPlayer", pvp: true));
        log.Entries.Add(Death(Dec2.AddHours(2), "A", "Vorkath", 8061));

        var killer = (await handler.Handle(new GetPublicDeathHiscoresQuery())).Value!.Entries[0].TopKiller;

        Assert.Equal("Pete Kayer", killer!.Name);
        Assert.Equal(2, killer.Deaths);
    }

    [Fact]
    public async Task DeathHiscores_TopKiller_UnknownKillersAreIgnoredAndTieGoesToFirstReached()
    {
        var (handler, log, _, _) = DeathHiscores();
        for (var i = 0; i < 5; i++)
            log.Entries.Add(Death(Dec2.AddMinutes(i), "A"));
        log.Entries.Add(Death(Dec2.AddHours(1), "A", "Zulrah", 2042));
        log.Entries.Add(Death(Dec2.AddHours(2), "A", "Vorkath", 8061));
        log.Entries.Add(Death(Dec2.AddHours(3), "A", "Vorkath", 8061));
        log.Entries.Add(Death(Dec2.AddHours(4), "A", "Zulrah", 2042));
        log.Entries.Add(Death(Dec2, "B"));

        var result = await handler.Handle(new GetPublicDeathHiscoresQuery());

        Assert.Equal("Vorkath", result.Value!.Entries[0].TopKiller!.Name);
        Assert.Null(result.Value.Entries[1].TopKiller);
    }

    [Fact]
    public async Task DeathHiscores_TopKillerImage_IsFetchedOnceThenServedFromStore()
    {
        var (handler, log, images, fetcher) = DeathHiscores();
        log.Entries.Add(Death(Dec2, "A", "Vorkath", 8061));

        var first = (await handler.Handle(new GetPublicDeathHiscoresQuery())).Value!.Entries[0].TopKiller!;
        await handler.Handle(new GetPublicDeathHiscoresQuery());

        Assert.Equal("/public/npcs/vorkath/image", first.ImageUrl);
        Assert.Single(fetcher.Fetched);
        Assert.NotNull(await images.GetAsync("vorkath"));
    }

    // -- Overview --

    [Fact]
    public async Task Overview_NoUsers_ReturnsZeroesAndEveryPointBasedRank()
    {
        var handler = new GetPublicOverviewHandler(_fixture.UserSummaryProjection, _fixture.RankThresholdProvider);

        var result = await handler.Handle(new GetPublicOverviewQuery());

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(0, result.Value!.ActiveMemberCount);
        Assert.Equal(0, result.Value.TotalClanPoints);
        Assert.Equal(12, result.Value.RankDistribution.Count);
        Assert.All(result.Value.RankDistribution, r => Assert.Equal(0, r.Count));
    }

    [Fact]
    public async Task Overview_CountsActiveUsersOnly()
    {
        await CreateMemberAsync(101, "Alpha", points: 100);
        await CreateMemberAsync(102, "Bravo");
        await CreateMemberAsync(103, "Gone", points: 500, active: false);
        var handler = new GetPublicOverviewHandler(_fixture.UserSummaryProjection, _fixture.RankThresholdProvider);

        var result = await handler.Handle(new GetPublicOverviewQuery());

        Assert.Equal(2, result.Value!.ActiveMemberCount);
        Assert.Equal(100, result.Value.TotalClanPoints);
        Assert.Equal(2, result.Value.RankDistribution.Sum(r => r.Count));
        Assert.Equal(1, result.Value.RankDistribution.Single(r => r.Rank.Name == "Bronze").Count);
    }

    // -- Ranks --

    [Fact]
    public async Task Ranks_ReturnsLadderAscendingByPoints()
    {
        var handler = new GetPublicRanksHandler(_fixture.RankThresholdProvider);

        var result = await handler.Handle(new GetPublicRanksQuery());

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(12, result.Value!.Ranks.Count);
        Assert.Equal(RankRef.Point(1, "Bronze"), result.Value.Ranks[0].Rank);
        Assert.Equal(RankRef.Point(12, "Dragonstone"), result.Value.Ranks[^1].Rank);
        Assert.Equal(result.Value.Ranks.OrderBy(r => r.PointsRequired).ToList(), result.Value.Ranks);
    }
}
