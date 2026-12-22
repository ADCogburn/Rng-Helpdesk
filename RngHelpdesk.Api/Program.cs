using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Npgsql;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Dink;
using RngHelpdesk.Api.Discord.Applications;
using RngHelpdesk.Api.Discord.PointRequests;
using RngHelpdesk.Api.Newsletters;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Contracts.Newsletters;
using RngHelpdesk.Infrastructure.Persistence.Guides;
using RngHelpdesk.Operations.Guides;
using RngHelpdesk.Infrastructure.Persistence.Newsletters;
using RngHelpdesk.Operations.Newsletters;
using RngHelpdesk.Contracts.PointRequests;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Infrastructure.Persistence.Events;
using RngHelpdesk.Operations.Events;
using RngHelpdesk.Api.Events;
using RngHelpdesk.Api.Points;
using RngHelpdesk.Contracts.Applications;
using RngHelpdesk.Infrastructure.Persistence.Discord;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Api.Serialization;
using RngHelpdesk.Api.Startup;
using RngHelpdesk.Api.Validators.Users;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Contracts.Common.Ranks.Queries;
using RngHelpdesk.Contracts.Points;
using RngHelpdesk.Contracts.Points.Commands;
using RngHelpdesk.Contracts.Points.Queries;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Users.Commands;
using RngHelpdesk.Contracts.Users.Queries;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Dink;
using RngHelpdesk.Infrastructure.Persistence.EventStore;
using RngHelpdesk.Operations.Dink;
using RngHelpdesk.Infrastructure.Persistence.Points;
using RngHelpdesk.Infrastructure.Persistence.Projections;
using RngHelpdesk.Infrastructure.Points;
using RngHelpdesk.Infrastructure.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Infrastructure.Users.RunescapeAccount;
using RngHelpdesk.Operations.Admin;
using RngHelpdesk.Operations.Common;
using RngHelpdesk.Operations.Points;
using RngHelpdesk.Operations.Public;
using RngHelpdesk.Operations.Security;
using RngHelpdesk.Operations.Services;
using RngHelpdesk.Operations.Users;
using RngHelpdesk.Operations.Users.RunescapeAccounts;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Fail fast on missing/placeholder secrets (outside Development) and on a half-configured Owner
// bootstrap, before anything below tries to use them.
StartupConfiguration.Validate(builder.Configuration, builder.Environment);
var ownerBootstrap = StartupConfiguration.OwnerBootstrap(builder.Configuration);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter());
        o.JsonSerializerOptions.Converters.Add(
            new UInt64StringJsonConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "RngHelpdesk API",
        Version = "v1"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter ONLY your JWT token: {your JWT token}"
    });

    options.AddSecurityRequirement((document) => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            StartupConfiguration.JwtValidationParameters(builder.Configuration, builder.Environment);
    });

// Liveness/readiness for hosts that start the API on demand (the Cloudflare Worker polls it before
// forwarding traffic). It only answers once projection replay below has finished, because the
// server starts listening at app.Run().
builder.Services.AddHealthChecks();

// Empty Cors:AllowedOrigins means no origin is allowed (never AllowAnyOrigin).
var allowedCorsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("DevCors", policy =>
    {
        policy
            .WithOrigins(allowedCorsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddAuthorization(opt =>
{
    opt.AddPolicy(AuthPolicies.AdminPlus, policy =>
        policy.RequireRole(AppRoleExtensions.StaffRoleNames.ToArray()));

    opt.AddPolicy(AuthPolicies.OwnerOnly, policy =>
        policy.RequireRole(AppRoleExtensions.OwnerAccessRoleNames.ToArray()));
});

// Per-IP limit on the anonymous Dink ingest endpoint (the per-RSN limit is in the handler).
// ASPNETCORE_FORWARDEDHEADERS_ENABLED makes RemoteIpAddress the real client behind the Worker.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RngHelpdesk.Api.Controllers.DinkIngestController.RateLimitPolicy, httpContext =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1)
            }));
    // Guide editor item search: per signed-in member (falls back to IP).
    options.AddPolicy(RngHelpdesk.Api.Controllers.GuidesController.ItemSearchRateLimitPolicy, httpContext =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            httpContext.User.Identity?.IsAuthenticated == true
                ? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "member"
                : httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1)
            }));
});

builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<LinkRunescapeAccountRequestValidator>();

// --- *** --- DI Container --- *** --- 

// -- Operations Level Handlers --

builder.Services.AddScoped<ICommandHandler<ChangeUserRoleCommand>, ChangeUserRoleHandler>();
builder.Services.AddScoped<IUserRoleService, UserRoleService>();
builder.Services.AddScoped<ICommandHandler<DeactivateUserRequest>, DeactivateUserHandler>();
builder.Services.AddScoped<ICommandHandler<ReactivateUserRequest>, ReactivateUserHandler>();
builder.Services.AddScoped<OwnerBootstrapper>();

var connectionString = builder.Configuration.GetConnectionString("RngHelpdeskDB")
    ?? throw new InvalidOperationException("Missing required connection string 'RngHelpdeskDB'.");

// Never probe for Kerberos/GSS: password auth over TLS is all we use, and loading the native
// GSSAPI library is a needless crash risk in the container.
connectionString = new NpgsqlConnectionStringBuilder(connectionString)
{
    GssEncryptionMode = GssEncryptionMode.Disable
}.ConnectionString;

void ConfigureAppDbContext(DbContextOptionsBuilder options) => options.UseNpgsql(connectionString);

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddDbContext<AppDbContext>(ConfigureAppDbContext);

builder.Services.AddSingleton<IEventStore, PostgresEventStore>();

// Scoped, matching AppDbContext's own (scoped) lifetime -- no captive-dependency mismatch to
// bridge with a caching wrapper the way the old commented-out CachingRankThresholdProvider did.
builder.Services.AddScoped<IRankThresholdProvider, PostgresRankThresholdProvider>();

// Write side for rank thresholds (issue #17), kept separate from the read-only provider above --
// same scoped/AppDbContext lifetime. Handlers call IRankReloader after a write so the
// RankResolver singleton below and the projections pick the change up without a restart.
builder.Services.AddScoped<IRankThresholdRepository, PostgresRankThresholdRepository>();
builder.Services.AddScoped<IDinkConfigStore, PostgresDinkConfigStore>();
builder.Services.AddScoped<IQueryHandler<GetDinkConfigQuery, GetDinkConfigResponse>, GetDinkConfigHandler>();
builder.Services.AddScoped<ICommandHandler<SaveDinkConfigCommand>, SaveDinkConfigHandler>();
builder.Services.AddScoped<IDinkTokenStore, PostgresDinkTokenStore>();
builder.Services.AddScoped<IDinkRoutingStore, PostgresDinkRoutingStore>();
builder.Services.AddScoped<IDinkAccountBindingStore, PostgresDinkAccountBindingStore>();
builder.Services.AddScoped<IDinkRequestLog, PostgresDinkRequestLog>();
builder.Services.AddScoped<IBigDropStore, PostgresBigDropStore>();
builder.Services.AddScoped<IItemIconStore, PostgresItemIconStore>();
builder.Services.AddHttpClient<IItemIconFetcher, WikiItemIconFetcher>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("RngHelpdesk/1.0");
});
builder.Services.AddScoped<IBigDropRecorder, BigDropRecorder>();
builder.Services.AddHttpClient<IItemCatalog, WikiItemCatalog>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("RngHelpdesk/1.0");
});
builder.Services.AddScoped<IQueryHandler<SearchGuideItemsQuery, GuideItemSearchView>, SearchGuideItemsHandler>();
builder.Services.AddScoped<IDinkDeathStore, PostgresDinkDeathStore>();
builder.Services.AddScoped<INpcImageStore, PostgresNpcImageStore>();
builder.Services.AddHttpClient<INpcImageFetcher, WikiNpcImageFetcher>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("RngHelpdesk/1.0");
});
builder.Services.AddScoped<IDinkClogStore, PostgresDinkClogStore>();
builder.Services.AddScoped<IClogRarityStore, PostgresClogRarityStore>();
builder.Services.AddHttpClient<IClogRarityFetcher, HttpClogRarityFetcher>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("RngHelpdesk/1.0");
});
builder.Services.AddScoped<ClogRarityRefresher>();
builder.Services.AddHostedService<ClogRarityWorker>();
builder.Services.AddHttpClient<IDiscordWebhookClient, HttpDiscordWebhookClient>(client =>
    client.Timeout = TimeSpan.FromSeconds(15));
// One API instance runs, so an in-memory per-RSN window is enough.
builder.Services.AddSingleton<DinkRsnRateLimiter>();
builder.Services.AddSingleton<DinkRelayDeduplicator>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICommandHandler<IngestDinkNotificationCommand, IngestDinkNotificationResponse>>(sp =>
    new IngestDinkNotificationHandler(
        sp.GetRequiredService<IDinkTokenStore>(),
        sp.GetRequiredService<IDinkAccountBindingStore>(),
        sp.GetRequiredService<IDinkRoutingStore>(),
        sp.GetRequiredService<IDinkRequestLog>(),
        sp.GetRequiredService<IDiscordWebhookClient>(),
        sp.GetRequiredService<IUserSummaryReadStore>(),
        sp.GetRequiredService<DinkRsnRateLimiter>(),
        sp.GetRequiredService<TimeProvider>(),
        bigDrops: sp.GetRequiredService<IBigDropRecorder>(),
        deduplicator: sp.GetRequiredService<DinkRelayDeduplicator>()));
builder.Services.AddScoped<IQueryHandler<GetDinkRoutingQuery, GetDinkRoutingResponse>, GetDinkRoutingHandler>();
builder.Services.AddScoped<ICommandHandler<SetDinkTypeWebhookCommand>, SetDinkTypeWebhookHandler>();
builder.Services.AddScoped<ICommandHandler<SetDinkPrimaryWebhookCommand>, SetDinkPrimaryWebhookHandler>();
builder.Services.AddScoped<IQueryHandler<GetDinkTokenStatusQuery, GetDinkTokenStatusResponse>, GetDinkTokenStatusHandler>();
builder.Services.AddScoped<IQueryHandler<GetDinkLogQuery, GetDinkLogResponse>, GetDinkLogHandler>();
builder.Services.AddScoped<ICommandHandler<RotateDinkTokenCommand, RotateDinkTokenResponse>, RotateDinkTokenHandler>();
builder.Services.AddScoped<IRankReloader, RankReloader>();

// RankResolver is a singleton built once at startup from a point-in-time snapshot of
// thresholds (not re-resolved per request), so it needs its own short-lived AppDbContext here,
// ahead of the DI container existing to hand out scoped ones.
var thresholdOptionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
ConfigureAppDbContext(thresholdOptionsBuilder);
var thresholdDbContextOptions = thresholdOptionsBuilder.Options;

IReadOnlyList<RankThreshold> rankThresholds;
await using (var thresholdDbContext = new AppDbContext(thresholdDbContextOptions))
{
    rankThresholds = await new PostgresRankThresholdProvider(thresholdDbContext).GetThresholdsAsync();
}

builder.Services.AddSingleton(new RankResolver(rankThresholds));

builder.Services.AddScoped<IQueryHandler<GetAllUsersQuery, GetAllUsersResponse>, GetAllUsersHandler>();
builder.Services.AddScoped<IQueryHandler<GetUserByIdQuery, GetUserResponse>, GetUserByIdHandler>();
builder.Services.AddScoped<IQueryHandler<GetUserByRunescapeUsernameQuery, GetUserResponse>, GetUserByRunescapeUsernameHandler>();
builder.Services.AddScoped<IQueryHandler<GetUsersByHistoricalRunescapeUsernameQuery, GetUsersResponse>, GetUsersHandler>();
builder.Services.AddScoped<IQueryHandler<GetUserLifecycleHistoryQuery, GetUserLifecycleHistoryResponse>, GetUserLifecycleHistoryHandler>();
builder.Services.AddScoped<ICommandHandler<CreateUserRequest, CreateUserResponse>, CreateUserHandler>();
builder.Services.AddScoped<ICommandHandler<ChangeOwnSignInNameCommand>, ChangeOwnSignInNameHandler>();
builder.Services.AddScoped<ICommandHandler<ChangeMemberSignInNameCommand>, ChangeMemberSignInNameHandler>();
builder.Services.AddScoped<IQueryHandler<GetMemberSignInNameQuery, GetMemberSignInNameResponse>, GetMemberSignInNameHandler>();
builder.Services.AddScoped<ICommandHandler<ResetMemberPasswordCommand, ResetMemberPasswordResponse>, ResetMemberPasswordHandler>();

builder.Services.AddScoped<IQueryHandler<GetRunescapeAccountsQuery, GetRunescapeAccountsResponse>, GetRunescapeAccountHandler>();
builder.Services.AddScoped<IQueryHandler<GetPreviousRunescapeAccountsQuery, GetRunescapeAccountsResponse>, GetPreviousRunescapeAccountsHandler>();
builder.Services.AddScoped<IQueryHandler<GetRunescapeAccountHistoryQuery, GetRunescapeAccountHistoryResponse>, GetRunescapeAccountHistoryHandler>();
builder.Services.AddScoped<ICommandHandler<LinkRunescapeAccountRequest>, LinkRunescapeAccountHandler>();
builder.Services.AddScoped<ICommandHandler<DelinkRunescapeAccountRequest>, DelinkRunescapeAccountHandler>();
builder.Services.AddScoped<ICommandHandler<RenameRunescapeAccountRequest>, RenameRunescapeAccountHandler>();

builder.Services.AddScoped<ICommandHandler<AddPointsToUserRequest>, AddPointsToUserHandler>();
builder.Services.AddScoped<ICommandHandler<RemovePointsFromUserRequest>, RemovePointsFromUserHandler>();
builder.Services.AddScoped<IQueryHandler<GetPointHistoryForUserQuery, GetPointHistoryForUserResponse>, GetPointHistoryForUserHandler>();

builder.Services.AddScoped<IQueryHandler<GetRankThresholdsQuery, GetRankThresholdsResponse>, GetRankThresholdsHandler>();
builder.Services.AddScoped<ICommandHandler<UpdateRankThresholdCommand>, UpdateRankThresholdHandler>();
builder.Services.AddScoped<ICommandHandler<AddPointRankCommand, RankRef>, AddPointRankHandler>();
builder.Services.AddScoped<ICommandHandler<RenamePointRankCommand>, RenamePointRankHandler>();
builder.Services.AddScoped<ICommandHandler<SetPointRankIconCommand>, SetPointRankIconHandler>();
builder.Services.AddScoped<ICommandHandler<DeletePointRankCommand>, DeletePointRankHandler>();

builder.Services.AddScoped<IQueryHandler<GetPublicOverviewQuery, GetPublicOverviewResponse>, GetPublicOverviewHandler>();
builder.Services.AddScoped<IQueryHandler<GetPublicRanksQuery, GetPublicRanksResponse>, GetPublicRanksHandler>();
builder.Services.AddScoped<IQueryHandler<GetPublicBigDropsQuery, GetPublicBigDropsResponse>, GetPublicBigDropsHandler>();
builder.Services.AddScoped<IQueryHandler<GetPublicLootHiscoresQuery, GetPublicLootHiscoresResponse>, GetPublicLootHiscoresHandler>();
builder.Services.AddScoped<IQueryHandler<GetPublicDeathHiscoresQuery, GetPublicDeathHiscoresResponse>, GetPublicDeathHiscoresHandler>();
builder.Services.AddScoped<IQueryHandler<GetPublicClogHiscoresQuery, GetPublicClogHiscoresResponse>, GetPublicClogHiscoresHandler>();
builder.Services.AddScoped<IQueryHandler<GetItemIconQuery, GetItemIconResponse>, GetItemIconHandler>();
builder.Services.AddScoped<IQueryHandler<GetNpcImageQuery, GetNpcImageResponse>, GetNpcImageHandler>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IQueryHandler<GetPublicCurrentEventQuery, GetPublicCurrentEventResponse>, GetPublicCurrentEventHandler>();

// -- Repositories --

builder.Services.AddSingleton<IUserRepository, PostgresUserRepository>();

// Scoped, matching AppDbContext's own (scoped) lifetime -- same reasoning as
// IRankThresholdProvider above.
builder.Services.AddScoped<ICredentialStore, PostgresCredentialStore>();

builder.Services.Configure<DiscordOptions>(builder.Configuration.GetSection("Discord"));
builder.Services.AddSingleton<IDiscordSignatureVerifier, Ed25519DiscordSignatureVerifier>();
builder.Services.AddSingleton<IReadOnlyList<DiscordCommand>>(DiscordCommands.All);
builder.Services.AddScoped<IApplicationStore, PostgresApplicationStore>();
builder.Services.AddSingleton<IDiscordBackground, DiscordBackground>();
builder.Services.AddHttpClient<IHiscoresClient, OsrsHiscoresClient>(client =>
{
    client.BaseAddress = new Uri("https://secure.runescape.com/m=hiscore_oldschool/");
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("RngHelpdesk/1.0");
});
builder.Services.AddHttpClient<IDiscordApi, DiscordApi>(client =>
{
    client.BaseAddress = new Uri("https://discord.com/api/v10/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<IPointsAwardNotifier, DiscordPointsAwardNotifier>();
builder.Services.AddScoped<IPointRequestStore, PostgresPointRequestStore>();
builder.Services.AddScoped<DiscordApplicationFlow>();
builder.Services.AddScoped<DiscordPointRequestFlow>();
builder.Services.AddScoped<DiscordInteractionHandler>();
builder.Services.AddHttpClient<DiscordCommandRegistrar>(client =>
{
    client.BaseAddress = new Uri("https://discord.com/api/v10/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHostedService<DiscordCommandRegistrationService>();
builder.Services.AddScoped<IClanEventStore, PostgresClanEventStore>();
builder.Services.Configure<WomOptions>(builder.Configuration.GetSection("Wom"));
builder.Services.AddHttpClient<IWomClient, HttpWomClient>(client =>
{
    client.BaseAddress = new Uri("https://api.wiseoldman.net/v2/");
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("protoklatos");
});
builder.Services.AddScoped<IWomCompetitionStore, PostgresWomCompetitionStore>();
builder.Services.AddScoped<IActivityPointsStore, PostgresActivityPointsStore>();
builder.Services.AddScoped<IQueryHandler<GetActivityPointsSettingsQuery, ActivityPointsSettingsView>, GetActivityPointsSettingsHandler>();
builder.Services.AddScoped<ICommandHandler<SaveActivityPointsSettingsCommand>, SaveActivityPointsSettingsHandler>();
// Wise Old Man allows 20 requests a minute without an API key and 100 with one.
builder.Services.AddSingleton(new ActivityPointsPace(
    string.IsNullOrWhiteSpace(builder.Configuration["Wom:ApiKey"]) ? TimeSpan.FromSeconds(3.2) : TimeSpan.FromMilliseconds(700)));
builder.Services.AddScoped<ActivityPointsRunner>();
builder.Services.AddHostedService<ActivityPointsWorker>();
builder.Services.AddScoped<INewsletterStore, PostgresNewsletterStore>();
builder.Services.AddScoped<INewsletterPoster, DiscordNewsletterPoster>();
builder.Services.AddScoped<NewsletterDraftBuilder>();
builder.Services.AddScoped<NewsletterDraftRunner>();
builder.Services.AddScoped<IQueryHandler<GetNewslettersQuery, NewslettersView>, GetNewslettersHandler>();
builder.Services.AddScoped<IQueryHandler<GetNewsletterQuery, NewsletterView>, GetNewsletterHandler>();
builder.Services.AddScoped<ICommandHandler<SaveNewsletterCommand>, SaveNewsletterHandler>();
builder.Services.AddScoped<ICommandHandler<PostNewsletterCommand>, PostNewsletterHandler>();
builder.Services.AddHostedService<NewsletterDraftWorker>();
builder.Services.AddScoped<IGuideStore, PostgresGuideStore>();
builder.Services.AddScoped<IQueryHandler<GetGuidesQuery, GuidesView>, GetGuidesHandler>();
builder.Services.AddScoped<IQueryHandler<GetGuideNamesQuery, GuideNamesView>, GetGuideNamesHandler>();
builder.Services.AddScoped<IQueryHandler<GetGuidePageQuery, GuidePageView>, GetGuidePageHandler>();
builder.Services.AddScoped<IQueryHandler<GetGuideVersionsQuery, GuideVersionsView>, GetGuideVersionsHandler>();
builder.Services.AddScoped<IQueryHandler<GetGuideVersionQuery, GuideVersionBodyView>, GetGuideVersionHandler>();
builder.Services.AddScoped<IQueryHandler<GetGuideSettingsQuery, GuideSettingsView>, GetGuideSettingsHandler>();
builder.Services.AddScoped<ICommandHandler<CreateGuidePageCommand, GuidePageView>, CreateGuidePageHandler>();
builder.Services.AddScoped<ICommandHandler<SaveGuidePageCommand, GuidePageView>, SaveGuidePageHandler>();
builder.Services.AddScoped<ICommandHandler<RevertGuidePageCommand, GuidePageView>, RevertGuidePageHandler>();
builder.Services.AddScoped<ICommandHandler<SetGuideLockedCommand>, SetGuideLockedHandler>();
builder.Services.AddScoped<ICommandHandler<SetGuideArchivedCommand>, SetGuideArchivedHandler>();
builder.Services.AddScoped<ICommandHandler<CreateGuideSectionCommand>, CreateGuideSectionHandler>();
builder.Services.AddScoped<ICommandHandler<RenameGuideSectionCommand>, RenameGuideSectionHandler>();
builder.Services.AddScoped<ICommandHandler<ReorderGuideSectionsCommand>, ReorderGuideSectionsHandler>();
builder.Services.AddScoped<ICommandHandler<DeleteGuideSectionCommand>, DeleteGuideSectionHandler>();
builder.Services.AddScoped<ICommandHandler<SetGuideMinimumRankCommand>, SetGuideMinimumRankHandler>();
builder.Services.AddScoped<ICommandHandler<SaveGuideItemLinkCommand>, SaveGuideItemLinkHandler>();
builder.Services.AddScoped<ICommandHandler<DeleteGuideItemLinkCommand>, DeleteGuideItemLinkHandler>();
builder.Services.AddScoped<ICommandHandler<SetDisplayNameCommand>, SetDisplayNameHandler>();
builder.Services.AddScoped<IDiscordEventLinkStore, PostgresDiscordEventLinkStore>();
builder.Services.AddHttpClient<IDiscordEventClient, HttpDiscordEventClient>(client =>
{
    client.BaseAddress = new Uri("https://discord.com/api/v10/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<DiscordEventSync>();
builder.Services.AddScoped<WomSync>();
builder.Services.AddScoped<IEventProgressSource, WomEventProgressSource>();
builder.Services.AddScoped<ICommandHandler<SaveEventCommand, long>, SaveEventHandler>();
builder.Services.AddScoped<ICommandHandler<CancelEventCommand>, CancelEventHandler>();
builder.Services.AddScoped<ICommandHandler<EnrollInEventCommand>, EnrollInEventHandler>();
builder.Services.AddScoped<ICommandHandler<LeaveEventCommand>, LeaveEventHandler>();
builder.Services.AddScoped<IQueryHandler<GetEventsQuery, GetEventsResponse>, GetEventsHandler>();
builder.Services.AddScoped<IQueryHandler<GetEventQuery, EventDetailView>, GetEventHandler>();
builder.Services.AddScoped<EventLifecycle>();
builder.Services.AddHostedService<EventLifecycleWorker>();
builder.Services.Configure<ExportOptions>(builder.Configuration.GetSection("Export"));
builder.Services.AddHttpClient<IDiscordDirectMessenger, HttpDiscordDirectMessenger>(client =>
{
    client.BaseAddress = new Uri("https://discord.com/api/v10/");
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHttpClient(ExportCommandRunner.HttpClientName, client =>
{
    client.BaseAddress = new Uri("https://discord.com/api/v10/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<MembersExportService>();
builder.Services.AddSingleton<IExportCommandRunner, ExportCommandRunner>();

// -- Projection (Singleton so read models are shared; SynchronousEventDispatcher captures them) --

builder.Services.AddSingleton<PointHistoryProjection>();
builder.Services.AddSingleton<IPointHistoryReadStore>(sp =>
    sp.GetRequiredService<PointHistoryProjection>());

builder.Services.AddSingleton<UserSummaryProjection>();
builder.Services.AddSingleton<IRankDependentProjection>(sp => sp.GetRequiredService<PointHistoryProjection>());
builder.Services.AddSingleton<IRankDependentProjection>(sp => sp.GetRequiredService<UserSummaryProjection>());
builder.Services.AddSingleton<IUserLookupReadStore>(sp =>
    sp.GetRequiredService<UserSummaryProjection>());
builder.Services.AddSingleton<IUserSummaryReadStore>(sp =>
    sp.GetRequiredService<UserSummaryProjection>());

builder.Services.AddSingleton<UserLifecycleHistoryProjection>();
builder.Services.AddSingleton<IUserLifecycleHistoryReadStore>(sp =>
    sp.GetRequiredService<UserLifecycleHistoryProjection>());

builder.Services.AddSingleton<RunescapeAccountHistoryProjection>();
builder.Services.AddSingleton<IRunescapeAccountHistoryReadStore>(sp =>
    sp.GetRequiredService<RunescapeAccountHistoryProjection>());

// -- Synchronous event dispatcher --
// Important: dispatcher and ProjectionRunner both receive the exact same singleton
// projection instances that the read-store interfaces resolve to.

static object[] GetProjectionInstances(IServiceProvider sp) => new object[]
{
    sp.GetRequiredService<PointHistoryProjection>(),
    sp.GetRequiredService<UserSummaryProjection>(),
    sp.GetRequiredService<UserLifecycleHistoryProjection>(),
    sp.GetRequiredService<RunescapeAccountHistoryProjection>()
};

builder.Services.AddSingleton<IEventDispatcher>(sp =>
    new SynchronousEventDispatcher(GetProjectionInstances(sp)));

builder.Services.AddScoped<IProjectionCheckpointStore, PostgresProjectionCheckpointStore>();

builder.Services.AddScoped<ProjectionRunner>(sp =>
    new ProjectionRunner(
        sp.GetRequiredService<IEventStore>(),
        sp.GetRequiredService<EventTypeRegistry>(),
        sp.GetRequiredService<IProjectionCheckpointStore>(),
        GetProjectionInstances(sp),
        (projection, position, ex) => sp.GetRequiredService<ILoggerFactory>()
            .CreateLogger<ProjectionRunner>()
            .LogError(ex, "Projection {Projection} failed on event at global position {Position}; the event is skipped for it", projection, position),
        (stored, ex) => sp.GetRequiredService<ILoggerFactory>()
            .CreateLogger<ProjectionRunner>()
            .LogError(ex, "Unreadable stored event skipped during replay: stream {StreamType}/{StreamId}, version {StreamVersion}, global position {Position}, type {EventType}",
                stored.StreamType, stored.StreamId, stored.StreamVersion, stored.GlobalPosition, stored.EventType)));

// Register the mapped Domain Events -> String names for permanent linkage, even if the classes change over time.
var registry = EventStoreRegistration.CreateRegistry();
builder.Services.AddSingleton(registry);

// TEMP: Seed in-mem data for debugging
//var userRepo = app.Services
//    .GetRequiredService<IUserRepository>() as InMemUserRepository;

//var dispatcher = app.Services
//    .GetRequiredService<IEventDispatcher>();

//var seedEvents = new IDomainEvent[]
//{
//    new UserCreatedEvent(
//        userId: 1,
//        authorityRole: AuthorityRole.Administrator,
//        discordAccounts: new[]
//        {
//            new DiscordAccount(
//                123456789012345678,
//                "Seeded Discord Account")
//        },
//        runescapeAccounts: Array.Empty<RunescapeAccount>()
//    )
//};

//userRepo!.Seed(1, seedEvents);

//dispatcher.Dispatch(seedEvents);

//var actorResolver = app.Services
//    .GetRequiredService<IActorUserResolver>();

//actorResolver.RegisterActor(
//    actorId: Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
//    actorType: ActorType.WebUser,
//    userId: 1
//);

//var authStore = app.Services.GetRequiredService<InMemoryAuthStore>();

//authStore.SeedUser(
//    userId: 1,
//    actorId: Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
//    username: "admin",
//    password: "password",
//    mustChangePassword: false
//);

// --- END TEMP ---

var app = builder.Build();
app.Logger.LogInformation("Startup: host built {SinceProcessStartMs} ms after process start", ElapsedSinceProcessStartMs());
app.Lifetime.ApplicationStarted.Register(() =>
    app.Logger.LogInformation("Startup: listening {SinceProcessStartMs} ms after process start", ElapsedSinceProcessStartMs()));

// Unexpected command failures become a 400 CommandResult; log them so real faults reach Cloudflare.
var commandLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("RngHelpdesk.Commands");
CommandHandler.OnUnexpectedException = ex => commandLogger.LogError(ex, "Unexpected exception in command handler");

// Rebuild the in-memory projections from Postgres event history before serving any requests --
// each projection replays from its own last checkpoint (or from 0 if its dictionary came up
// empty, e.g. after a restart).
using (var scope = app.Services.CreateScope())
{
    var runner = scope.ServiceProvider.GetRequiredService<ProjectionRunner>();
    var replayTimer = System.Diagnostics.Stopwatch.StartNew();
    await runner.RunAsync();
    app.Logger.LogInformation(
        "Startup: projection replay took {ReplayMs} ms; {SinceProcessStartMs} ms since process start",
        replayTimer.ElapsedMilliseconds, ElapsedSinceProcessStartMs());
}

// First-Owner bootstrap for a fresh database (any environment). Runs after projection replay so
// the existence check and the dispatched events see current state. Never log the password.
if (ownerBootstrap is not null)
{
    using var scope = app.Services.CreateScope();
    var bootstrapper = scope.ServiceProvider.GetRequiredService<OwnerBootstrapper>();

    if (await bootstrapper.BootstrapAsync(ownerBootstrap))
        app.Logger.LogInformation(
            "Bootstrapped Owner user {UserId} with username {Username}; password must be changed at first login.",
            ownerBootstrap.DiscordId, ownerBootstrap.Username);
    else
        app.Logger.LogInformation(
            "Owner bootstrap skipped: user {UserId} already exists. The Bootstrap:* settings can be removed.",
            ownerBootstrap.DiscordId);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using var scope = app.Services.CreateScope();

    var userRepo = scope.ServiceProvider
        .GetRequiredService<IUserRepository>();

    var credentialStore = scope.ServiceProvider
        .GetRequiredService<ICredentialStore>();

    var dispatcher = scope.ServiceProvider
        .GetRequiredService<IEventDispatcher>();

    var roleService = scope.ServiceProvider
        .GetRequiredService<IUserRoleService>();

    const ulong adminId = 123456789012345678UL;

    // The event store (Postgres) persists across restarts, unlike the in-mem credential
    // store below, so only seed the aggregate/role once rather than on every startup.
    if (!await userRepo.ExistsAsync(adminId))
    {
        var user = User.Create(
            actingUserId: adminId,
            discordAccount: new DiscordAccount(
                adminId,
                "admin"),
            runescapeAccounts: []);

        var events = await userRepo.SaveAsync(user);
        dispatcher.Dispatch(events);

        var roleEvents = await roleService.ChangeRoleAsync(
            actingUserId: adminId,
            userId: adminId,
            oldRole: AppRole.Member,
            newRole: AppRole.Owner);

        dispatcher.Dispatch(roleEvents);
    }

    await credentialStore.SeedCredentialsAsync(
        userId: adminId,
        username: "admin",
        password: "password");
}

app.UseHttpsRedirection();

app.UseCors("DevCors");

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

// The commit the running image was built from (build-id.txt, written by CI). The Worker compares it
// with its own build id to detect a container left running on an older image.
var buildId = File.Exists(Path.Combine(AppContext.BaseDirectory, "build-id.txt"))
    ? File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "build-id.txt")).Trim()
    : "unknown";
app.MapGet("/build-id", () => Results.Text(buildId)).AllowAnonymous();

app.Run();

static long ElapsedSinceProcessStartMs() =>
    (long)(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds;
