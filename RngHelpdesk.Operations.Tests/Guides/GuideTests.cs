using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Guides;
using RngHelpdesk.Operations.Guides;

namespace RngHelpdesk.Operations.Tests.Guides;

public class GuideTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryGuideStore _store = new();

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private async Task<ulong> AddMemberAsync(ulong id, int points = 0, AppRole role = AppRole.Member)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"), [new RunescapeAccount($"rsn{id}")]);
        if (points > 0)
        {
            user.AddClanPoints(TestUsers.DefaultActingUserId, points, "test");
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRepository.SaveAsync(user));
        }

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));

        return id;
    }

    // Mithril is the default minimum and needs 100 points.
    private Task<ulong> AddEditorAsync(ulong id) => AddMemberAsync(id, 100);
    private Task<ulong> AddStaffAsync(ulong id) => AddMemberAsync(id, 0, AppRole.Administrator);

    private CreateGuidePageHandler Create() => new(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider, new FixedClock(Now));
    private SaveGuidePageHandler Save() => new(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider, new FixedClock(Now));
    private RevertGuidePageHandler Revert() => new(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider, new FixedClock(Now));
    private GetGuidePageHandler Get() => new(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider);
    private GetGuidesHandler List() => new(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider);

    private async Task<int> SectionAsync(string name = "Skilling") => (await _store.CreateSectionAsync(name))!.Id;

    private async Task<long> NewGuideAsync(ulong by, string name = "Fishing", string body = "Use a rod.")
    {
        var result = await Create().Handle(new CreateGuidePageCommand(by, name, PageKind.Guide, await SectionAsync(), body, null));
        Assert.True(result.Success, result.Error);
        return result.Value!.Id;
    }

    [Fact]
    public async Task Create_RequiresTheMinimumRank()
    {
        var newcomer = await AddMemberAsync(1, 10);
        var result = await Create().Handle(new CreateGuidePageCommand(newcomer, "Fishing", PageKind.Guide, await SectionAsync(), "text", null));

        Assert.False(result.Success);
        Assert.Equal(GuideAccess.CannotEditError, result.Error);
    }

    [Fact]
    public async Task Create_AllowsAMemberAtTheMinimumRankAndStaffRegardlessOfPoints()
    {
        var editor = await AddEditorAsync(1);
        var staff = await AddStaffAsync(2);

        Assert.True((await Create().Handle(new CreateGuidePageCommand(editor, "A", PageKind.Guide, await SectionAsync(), "text", null))).Success);
        Assert.True((await Create().Handle(new CreateGuidePageCommand(staff, "B", PageKind.Concept, null, "text", null))).Success);
    }

    [Fact]
    public async Task Create_RefusesADeactivatedMember()
    {
        var editor = await AddEditorAsync(1);
        var user = (await _fixture.UserRepository.GetByIdAsync(editor))!;
        user.Deactivate(TestUsers.DefaultActingUserId);
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRepository.SaveAsync(user));

        var result = await Create().Handle(new CreateGuidePageCommand(editor, "A", PageKind.Concept, null, "text", null));

        Assert.False(result.Success);
    }

    [Fact]
    public async Task OwnerChosenMinimumRankReplacesTheDefault()
    {
        var member = await AddMemberAsync(1, 100);
        var owner = await AddMemberAsync(2, 0, AppRole.Owner);
        var set = new SetGuideMinimumRankHandler(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider, new FixedClock(Now));

        // Rank 5 (Adamant) needs more than the member's 100 points.
        var ranks = await _fixture.RankThresholdProvider.GetThresholdsAsync();
        var higher = ranks.Where(r => !r.IsStaff && r.PointsRequired > 100).OrderBy(r => r.PointsRequired).First();

        Assert.False((await set.Handle(new SetGuideMinimumRankCommand(member, higher.Rank.Id!.Value))).Success);
        Assert.True((await set.Handle(new SetGuideMinimumRankCommand(owner, higher.Rank.Id!.Value))).Success);
        Assert.False((await Create().Handle(new CreateGuidePageCommand(member, "A", PageKind.Concept, null, "text", null))).Success);
    }

    [Fact]
    public async Task Names_AreUniqueIgnoringCase_ArchivedPagesIncluded()
    {
        var staff = await AddStaffAsync(1);
        var id = await NewGuideAsync(staff, "Fishing");
        await new SetGuideArchivedHandler(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider)
            .Handle(new SetGuideArchivedCommand(staff, id, true));

        var again = await Create().Handle(new CreateGuidePageCommand(staff, "  fishING ", PageKind.Concept, null, "text", null));

        Assert.False(again.Success);
        Assert.Contains("already exists", again.Error);
    }

    [Fact]
    public async Task Save_AddsAVersionAndKeepsTheOldOne()
    {
        var editor = await AddEditorAsync(1);
        var id = await NewGuideAsync(editor);

        var saved = await Save().Handle(new SaveGuidePageCommand(editor, id, 1, "Use a net.", null, "better"));

        Assert.True(saved.Success, saved.Error);
        Assert.Equal(2, saved.Value!.Version);
        Assert.Equal("Use a net.", saved.Value.Body);
        Assert.Equal("Use a rod.", (await _store.GetVersionAsync(id, 1))!.Body);
        Assert.Equal("rsn1", saved.Value.Author);
    }

    [Fact]
    public async Task Save_FromAStaleVersionIsAConflictCarryingTheNewerPage()
    {
        var editor = await AddEditorAsync(1);
        var other = await AddEditorAsync(2);
        var id = await NewGuideAsync(editor);
        await Save().Handle(new SaveGuidePageCommand(other, id, 1, "Their text.", null, null));

        var stale = await Save().Handle(new SaveGuidePageCommand(editor, id, 1, "My text.", null, null));

        Assert.Equal(ResultStatus.Conflict, stale.Status);
        Assert.Equal("Their text.", stale.Value!.Body);
        Assert.Equal(2, (await _store.GetPageAsync(id))!.CurrentVersion);
    }

    [Fact]
    public async Task LockedPage_CanOnlyBeEditedByStaff()
    {
        var editor = await AddEditorAsync(1);
        var staff = await AddStaffAsync(2);
        var id = await NewGuideAsync(editor);
        var locker = new SetGuideLockedHandler(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider);

        Assert.False((await locker.Handle(new SetGuideLockedCommand(editor, id, true))).Success);
        Assert.True((await locker.Handle(new SetGuideLockedCommand(staff, id, true))).Success);

        var refused = await Save().Handle(new SaveGuidePageCommand(editor, id, 1, "new", null, null));
        Assert.Equal(GuideAccess.LockedError, refused.Error);
        Assert.False((await Get().Handle(new GetGuidePageQuery(editor, id))).Value!.CanEdit);
        Assert.True((await Save().Handle(new SaveGuidePageCommand(staff, id, 1, "staff text", null, null))).Success);

        await locker.Handle(new SetGuideLockedCommand(staff, id, false));
        Assert.True((await Save().Handle(new SaveGuidePageCommand(editor, id, 2, "open again", null, null))).Success);
    }

    [Fact]
    public async Task Revert_SavesTheOldTextAsANewVersion()
    {
        var editor = await AddEditorAsync(1);
        var id = await NewGuideAsync(editor, body: "first");
        await Save().Handle(new SaveGuidePageCommand(editor, id, 1, "second", null, null));

        var reverted = await Revert().Handle(new RevertGuidePageCommand(editor, id, 2, 1));

        Assert.True(reverted.Success, reverted.Error);
        Assert.Equal(3, reverted.Value!.Version);
        Assert.Equal("first", reverted.Value.Body);
        Assert.Equal(3, (await _store.ListVersionsAsync(id)).Count);
    }

    [Fact]
    public async Task Revert_ToAMissingVersionOrFromAStaleOneFails()
    {
        var editor = await AddEditorAsync(1);
        var id = await NewGuideAsync(editor);

        Assert.False((await Revert().Handle(new RevertGuidePageCommand(editor, id, 1, 9))).Success);
        await Save().Handle(new SaveGuidePageCommand(editor, id, 1, "second", null, null));
        Assert.Equal(ResultStatus.Conflict, (await Revert().Handle(new RevertGuidePageCommand(editor, id, 1, 1))).Status);
    }

    [Fact]
    public async Task Archive_HidesThePageFromMembersAndListsKeepHistory()
    {
        var editor = await AddEditorAsync(1);
        var staff = await AddStaffAsync(2);
        var id = await NewGuideAsync(editor);
        var archive = new SetGuideArchivedHandler(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider);

        Assert.False((await archive.Handle(new SetGuideArchivedCommand(editor, id, true))).Success);
        Assert.True((await archive.Handle(new SetGuideArchivedCommand(staff, id, true))).Success);

        Assert.Equal(ResultStatus.NotFound, (await Get().Handle(new GetGuidePageQuery(editor, id))).Status);
        Assert.True((await Get().Handle(new GetGuidePageQuery(staff, id))).Success);
        Assert.Empty((await List().Handle(new GetGuidesQuery(editor))).Value!.Sections.SelectMany(s => s.Guides));
        Assert.Single((await List().Handle(new GetGuidesQuery(staff))).Value!.Archived);
        Assert.False((await Save().Handle(new SaveGuidePageCommand(staff, id, 1, "x", null, null))).Success);

        await archive.Handle(new SetGuideArchivedCommand(staff, id, false));
        Assert.Single((await List().Handle(new GetGuidesQuery(editor))).Value!.Sections.SelectMany(s => s.Guides));
    }

    [Fact]
    public async Task Concepts_AreNotListed_AndGuidesNeedASection()
    {
        var editor = await AddEditorAsync(1);
        await Create().Handle(new CreateGuidePageCommand(editor, "Drop rate", PageKind.Concept, null, "text", null));

        Assert.Empty((await List().Handle(new GetGuidesQuery(editor))).Value!.Sections.SelectMany(s => s.Guides));
        Assert.False((await Create().Handle(new CreateGuidePageCommand(editor, "No section", PageKind.Guide, null, "text", null))).Success);
    }

    [Fact]
    public async Task Sections_AreStaffOnly_AndOnlyEmptyOnesCanBeDeleted()
    {
        var editor = await AddEditorAsync(1);
        var staff = await AddStaffAsync(2);
        var create = new CreateGuideSectionHandler(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider);
        var delete = new DeleteGuideSectionHandler(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider);

        Assert.False((await create.Handle(new CreateGuideSectionCommand(editor, "Quests"))).Success);
        Assert.True((await create.Handle(new CreateGuideSectionCommand(staff, "Quests"))).Success);
        Assert.False((await create.Handle(new CreateGuideSectionCommand(staff, "QUESTS"))).Success);

        var sectionId = (await _store.ListSectionsAsync()).Single().Id;
        await Create().Handle(new CreateGuidePageCommand(editor, "Cook's Assistant", PageKind.Guide, sectionId, "text", null));
        Assert.False((await delete.Handle(new DeleteGuideSectionCommand(staff, sectionId))).Success);
    }

    [Fact]
    public async Task EditorsCanMoveAGuideBetweenSections()
    {
        var editor = await AddEditorAsync(1);
        var id = await NewGuideAsync(editor);
        var bosses = await SectionAsync("Bosses");

        var moved = await Save().Handle(new SaveGuidePageCommand(editor, id, 1, "Use a rod.", bosses, "moved"));

        Assert.True(moved.Success, moved.Error);
        Assert.Equal(bosses, moved.Value!.SectionId);
    }

    [Fact]
    public async Task LinkedFrom_ListsPagesWithAWikiLinkIgnoringCaseAndAlias()
    {
        var editor = await AddEditorAsync(1);
        var target = await NewGuideAsync(editor, "Door Altar");
        await Create().Handle(new CreateGuidePageCommand(editor, "Kril", PageKind.Concept, null, "Try the [[door altar|altar]] method.", null));
        await Create().Handle(new CreateGuidePageCommand(editor, "Other", PageKind.Concept, null, "No link, `[[door altar]]` in code.", null));

        var page = (await Get().Handle(new GetGuidePageQuery(editor, target))).Value!;

        Assert.Equal("Kril", Assert.Single(page.LinkedFrom).Name);
    }

    [Fact]
    public async Task LinkedFrom_DropsAnArchivedLinker()
    {
        var editor = await AddEditorAsync(1);
        var staff = await AddStaffAsync(2);
        var target = await NewGuideAsync(editor, "Fishing");
        var linker = (await Create().Handle(new CreateGuidePageCommand(editor, "Cooking", PageKind.Concept, null, "[[Fishing]]", null))).Value!.Id;
        await _store.SetArchivedAsync(linker, true);

        Assert.Empty((await Get().Handle(new GetGuidePageQuery(staff, target))).Value!.LinkedFrom);
    }

    [Fact]
    public async Task Names_ListsLivePagesOfBothKinds()
    {
        var editor = await AddEditorAsync(1);
        await NewGuideAsync(editor, "Fishing");
        var concept = (await Create().Handle(new CreateGuidePageCommand(editor, "Door altar", PageKind.Concept, null, "x", null))).Value!.Id;
        var gone = (await Create().Handle(new CreateGuidePageCommand(editor, "Old", PageKind.Concept, null, "x", null))).Value!.Id;
        await _store.SetArchivedAsync(gone, true);

        var names = (await new GetGuideNamesHandler(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider).Handle(new GetGuideNamesQuery(editor))).Value!;

        Assert.Equal(["Door altar", "Fishing"], names.Pages.Select(p => p.Name));
        Assert.Equal(PageKind.Concept, names.Pages.First(p => p.Id == concept).Kind);
    }

    [Fact]
    public async Task LinkedFrom_ListsPagesWithAMarkdownLinkToThisOne()
    {
        var editor = await AddEditorAsync(1);
        var target = await NewGuideAsync(editor, "Fishing");
        await Create().Handle(new CreateGuidePageCommand(editor, "Cooking", PageKind.Concept, null, $"Needs [fishing](/guides/{target}).", null));

        var page = (await Get().Handle(new GetGuidePageQuery(editor, target))).Value!;

        Assert.Equal("Cooking", Assert.Single(page.LinkedFrom).Name);
    }

    [Fact]
    public async Task DisplayName_MustBeOneOfTheMembersRsns()
    {
        var editor = await AddEditorAsync(1);
        var set = new SetDisplayNameHandler(_fixture.UserSummaryProjection, _store);

        Assert.False((await set.Handle(new SetDisplayNameCommand(editor, "someone else"))).Success);
        Assert.True((await set.Handle(new SetDisplayNameCommand(editor, "RSN1"))).Success);
        Assert.Equal("rsn1", await _store.GetDisplayNameAsync(editor));
    }

    [Fact]
    public async Task UnknownCallersAreRefused()
    {
        Assert.False((await List().Handle(new GetGuidesQuery(999))).Success);
    }

    private SaveGuideItemLinkHandler SaveLink(Infrastructure.Persistence.Dink.InMemoryBigDropStore icons) =>
        new(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider, icons, new FixedClock(Now));

    private DeleteGuideItemLinkHandler DeleteLink() => new(_fixture.UserSummaryProjection, _store, _fixture.RankThresholdProvider);

    [Fact]
    public async Task ItemLink_EditorTeachesItAndStaffRemovesIt()
    {
        var icons = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        await icons.SaveAsync(77, new Contracts.Dink.ItemIcon([1], "image/png"));
        var editor = await AddEditorAsync(1);
        var staff = await AddStaffAsync(2);

        Assert.True((await SaveLink(icons).Handle(new SaveGuideItemLinkCommand(editor, "Dharoks Greataxe", 77))).Success);
        Assert.Single(await _store.FindItemLinksAsync("dharoks", 8));

        Assert.False((await DeleteLink().Handle(new DeleteGuideItemLinkCommand(editor, "Dharoks Greataxe"))).Success);
        Assert.True((await DeleteLink().Handle(new DeleteGuideItemLinkCommand(staff, "dharoks greataxe"))).Success);
        Assert.Empty(await _store.FindItemLinksAsync("dharoks", 8));
    }

    [Fact]
    public async Task ItemLink_RefusesNewcomersAndUnknownIcons()
    {
        var icons = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        await icons.SaveAsync(77, new Contracts.Dink.ItemIcon([1], "image/png"));
        var newcomer = await AddMemberAsync(1, 10);
        var editor = await AddEditorAsync(2);

        Assert.False((await SaveLink(icons).Handle(new SaveGuideItemLinkCommand(newcomer, "Dharoks Greataxe", 77))).Success);
        Assert.False((await SaveLink(icons).Handle(new SaveGuideItemLinkCommand(editor, "Dharoks Greataxe", 78))).Success);
    }
}
