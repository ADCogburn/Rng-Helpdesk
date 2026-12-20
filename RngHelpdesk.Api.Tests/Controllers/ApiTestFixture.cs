using RngHelpdesk.Api.Validators.Users;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Common;
using RngHelpdesk.Infrastructure.Persistence.Dink;
using RngHelpdesk.Infrastructure.Persistence.EventStore;
using RngHelpdesk.Infrastructure.Persistence.Points;
using RngHelpdesk.Infrastructure.Points;
using RngHelpdesk.Infrastructure.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Infrastructure.Users.RunescapeAccount;
using RngHelpdesk.Operations.Admin;
using RngHelpdesk.Operations.Points;
using RngHelpdesk.Operations.Public;
using RngHelpdesk.Operations.Security;
using RngHelpdesk.Operations.Services;
using RngHelpdesk.Operations.Users;
using RngHelpdesk.Operations.Users.RunescapeAccounts;

namespace RngHelpdesk.Api.Tests.Controllers;

/// <summary>
/// Wires the same in-memory collaborators and projection singleton-sharing as
/// RngHelpdesk.Api/Program.cs's Development composition (mirrors
/// RngHelpdesk.Operations.Tests/OperationsTestFixture.cs), plus factory methods for the real
/// handler instances each controller depends on.
/// </summary>
internal sealed class ApiTestFixture
{
    public InMemUserRepository UserRepository { get; } = new();
    public InMemoryEventStore EventStore { get; } = new();
    public InMemoryCredentialStore CredentialStore { get; } = new();
    public InMemoryRankThresholdProvider RankThresholdProvider { get; } = new();
    public RankResolver RankResolver { get; }
    public IRankReloader RankReloader { get; }

    public UserSummaryProjection UserSummaryProjection { get; }
    public PointHistoryProjection PointHistoryProjection { get; }
    public UserLifecycleHistoryProjection UserLifecycleHistoryProjection { get; } = new();
    public RunescapeAccountHistoryProjection RunescapeAccountHistoryProjection { get; } = new();

    public IEventDispatcher EventDispatcher { get; }
    public IUserRoleService UserRoleService { get; }

    public ApiTestFixture()
    {
        RankResolver = new RankResolver(RankThresholdProvider.GetThresholdsAsync().GetAwaiter().GetResult());
        UserSummaryProjection = new UserSummaryProjection(RankResolver);
        PointHistoryProjection = new PointHistoryProjection(RankResolver);
        RankReloader = new RankReloader(RankThresholdProvider, RankResolver, [UserSummaryProjection, PointHistoryProjection]);

        EventDispatcher = new SynchronousEventDispatcher(new object[]
        {
            PointHistoryProjection,
            UserSummaryProjection,
            UserLifecycleHistoryProjection,
            RunescapeAccountHistoryProjection
        });

        UserRoleService = new UserRoleService(EventStore);
    }

    /// <summary>
    /// Creates a User via the real aggregate factory, saves it to the repository, and dispatches
    /// the resulting events through every projection, mirroring how Program.cs seeds users.
    /// </summary>
    public async Task<User> CreateAndDispatchUserAsync(
        ulong actingUserId,
        DiscordAccount discordAccount,
        IEnumerable<RunescapeAccount>? runescapeAccounts = null)
    {
        var user = User.Create(actingUserId, discordAccount, runescapeAccounts ?? []);
        var events = await UserRepository.SaveAsync(user);
        EventDispatcher.Dispatch(events);
        return user;
    }

    // -- Admin --

    public CreateUserHandler CreateCreateUserHandler()
        => new(UserSummaryProjection, UserRepository, EventDispatcher, CredentialStore);

    public ChangeUserRoleHandler CreateChangeUserRoleHandler()
        => new(UserRoleService, UserSummaryProjection, EventDispatcher);

    public DeactivateUserHandler CreateDeactivateUserHandler()
        => new(UserRepository, EventDispatcher);

    public ReactivateUserHandler CreateReactivateUserHandler()
        => new(UserRepository, EventDispatcher);

    public ChangeMemberSignInNameHandler CreateChangeMemberSignInNameHandler()
        => new(CredentialStore, UserSummaryProjection);

    public GetMemberSignInNameHandler CreateGetMemberSignInNameHandler()
        => new(CredentialStore, UserSummaryProjection);

    public ResetMemberPasswordHandler CreateResetMemberPasswordHandler()
        => new(CredentialStore, UserSummaryProjection);

    // -- Auth --

    public ChangeOwnSignInNameHandler CreateChangeOwnSignInNameHandler()
        => new(CredentialStore);

    // -- Ranks --

    public AddPointRankHandler CreateAddPointRankHandler()
        => new(RankThresholdProvider, RankThresholdProvider, RankReloader, UserSummaryProjection);

    public RenamePointRankHandler CreateRenamePointRankHandler()
        => new(RankThresholdProvider, RankThresholdProvider, RankReloader, UserSummaryProjection);

    public SetPointRankIconHandler CreateSetPointRankIconHandler()
        => new(RankThresholdProvider, RankThresholdProvider, RankReloader, UserSummaryProjection);

    public DeletePointRankHandler CreateDeletePointRankHandler()
        => new(RankThresholdProvider, RankThresholdProvider, RankReloader, UserSummaryProjection);

    public GetRankThresholdsHandler CreateGetRankThresholdsHandler()
        => new(RankThresholdProvider);

    public UpdateRankThresholdHandler CreateUpdateRankThresholdHandler()
        => new(RankThresholdProvider, RankThresholdProvider, RankReloader, UserSummaryProjection);

    // -- Public --

    public GetPublicOverviewHandler CreateGetPublicOverviewHandler()
        => new(UserSummaryProjection, RankThresholdProvider);

    public GetPublicRanksHandler CreateGetPublicRanksHandler()
        => new(RankThresholdProvider);

    public InMemoryBigDropStore BigDrops { get; } = new();

    public GetPublicBigDropsHandler CreateGetPublicBigDropsHandler()
        => new(BigDrops, BigDrops, UserSummaryProjection);

    public GetPublicLootHiscoresHandler CreateGetPublicLootHiscoresHandler()
        => new(BigDrops, BigDrops, UserSummaryProjection, TimeProvider.System);

    public InMemoryDinkIngestStore DinkIngest { get; } = new();
    public InMemoryNpcImageStore NpcImages { get; } = new();

    public GetPublicDeathHiscoresHandler CreateGetPublicDeathHiscoresHandler()
        => new(DinkIngest, NpcImages, new NoNpcImageFetcher(), UserSummaryProjection, TimeProvider.System);

    public InMemoryClogRarityStore ClogRarity { get; } = new();

    public GetPublicClogHiscoresHandler CreateGetPublicClogHiscoresHandler()
        => new(DinkIngest, ClogRarity, BigDrops, UserSummaryProjection, TimeProvider.System);

    public GetNpcImageHandler CreateGetNpcImageHandler()
        => new(NpcImages);

    private sealed class NoNpcImageFetcher : RngHelpdesk.Contracts.Dink.INpcImageFetcher
    {
        public Task<RngHelpdesk.Contracts.Dink.NpcImage?> FetchAsync(string npcName, CancellationToken ct = default)
            => Task.FromResult<RngHelpdesk.Contracts.Dink.NpcImage?>(null);
    }

    public GetItemIconHandler CreateGetItemIconHandler()
        => new(BigDrops);

    // -- Users --

    public GetAllUsersHandler CreateGetAllUsersHandler()
        => new(UserSummaryProjection);

    public GetUserByIdHandler CreateGetUserByIdHandler()
        => new(UserSummaryProjection);

    public GetUserByRunescapeUsernameHandler CreateGetUserByRunescapeUsernameHandler()
        => new(UserSummaryProjection);

    public GetUsersHandler CreateGetUsersHandler()
        => new(RunescapeAccountHistoryProjection, UserSummaryProjection);

    public GetUserLifecycleHistoryHandler CreateGetUserLifecycleHistoryHandler()
        => new(UserLifecycleHistoryProjection, UserSummaryProjection);

    // -- Points --

    public AddPointsToUserHandler CreateAddPointsToUserHandler(IPointsAwardNotifier? notifier = null)
        => new(UserRepository, EventDispatcher, notifier);

    public RemovePointsFromUserHandler CreateRemovePointsFromUserHandler()
        => new(UserRepository, EventDispatcher);

    public GetPointHistoryForUserHandler CreateGetPointHistoryForUserHandler()
        => new(PointHistoryProjection, UserSummaryProjection);

    // -- Runescape accounts --

    public GetRunescapeAccountHandler CreateGetRunescapeAccountHandler()
        => new(UserSummaryProjection);

    public GetPreviousRunescapeAccountsHandler CreateGetPreviousRunescapeAccountsHandler()
        => new(RunescapeAccountHistoryProjection);

    public GetRunescapeAccountHistoryHandler CreateGetRunescapeAccountHistoryHandler()
        => new(RunescapeAccountHistoryProjection);

    public LinkRunescapeAccountHandler CreateLinkRunescapeAccountHandler()
        => new(UserRepository, EventDispatcher, new LinkRunescapeAccountRequestValidator());

    public DelinkRunescapeAccountHandler CreateDelinkRunescapeAccountHandler()
        => new(UserRepository, EventDispatcher);

    public RenameRunescapeAccountHandler CreateRenameRunescapeAccountHandler()
        => new(UserRepository, EventDispatcher);
}
