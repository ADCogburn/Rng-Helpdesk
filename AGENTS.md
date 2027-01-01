# AGENTS.md

Guidance for coding agents in this repository. `CLAUDE.md` only imports this file; keep all
guidance here.

## What this is

RngHelpdesk tracks a RuneScape clan's Discord members, their linked RuneScape accounts, and a
clan-points/rank system. `RngHelpdesk.Api` is a .NET 10 event-sourced CQRS backend; `web/` is the
React frontend; the Discord bot (slash commands) is part of `RngHelpdesk.Api`.

## Commands

```powershell
dotnet build RngHelpdesk.slnx
dotnet test RngHelpdesk.slnx
dotnet run --project RngHelpdesk.Api         # needs Postgres, even in Development
```

Frontend commands are in `web/package.json`, run from `web/`.

Read before you start:

- Running the API for the first time, or any Postgres/connection error at startup →
  [`docs/dev/local-setup.md`](docs/dev/local-setup.md)
- Debugging in VS Code, or calling the API by hand with Bruno →
  [`docs/dev/debugging.md`](docs/dev/debugging.md)
- Writing tests, or running `RngHelpdesk.Infrastructure.Tests` (Docker/Podman) →
  [`docs/dev/testing.md`](docs/dev/testing.md)
- Working in `web/` → [`web/README.md`](web/README.md)
- Changing the PR preview (`.github/workflows/preview.yml`, `deploy/preview/`) →
  [`docs/dev/preview.md`](docs/dev/preview.md)
- Deploying, or changing `Dockerfile`, `deploy/cloudflare/` or anything the API reads from
  configuration at startup → [`docs/dev/deploy-cloudflare.md`](docs/dev/deploy-cloudflare.md)

## Branching model

Branches come off `master`, and PRs target `master`. `master` reflects production: merging a PR
into it deploys to Cloudflare (`.github/workflows/deploy-cloudflare.yml`), so keep each PR small
enough to review and ship on its own. `development` is no longer used; don't branch from it or
target it.

## Production

One Cloudflare Worker (`deploy/cloudflare/`) serves `web/dist` and forwards `/api/*`, prefix
stripped, to a single `RngHelpdesk.Api` container built from the root `Dockerfile`; Postgres is
external. The custom domain sits on Cloudflare's network, which absorbs volumetric DDoS. Before a
request reaches the Durable Object the Worker rate-limits `/api` per client IP
(`enforceApiRateLimit` in `deploy/cloudflare/src/rateLimit.ts`: 300 requests per minute, and 10
login POSTs per minute); a 429 from that check never starts the container. `POST /api/discord/interactions`
skips the IP limit because Discord's signature is the credential. The Worker routes every request
to one Durable Object, so exactly one API instance runs, which the in-memory projections require.
Keep it that way. The container sleeps when idle and
cold-starts on the next request; the Worker waits on `GET /health`, which answers only after
projection replay. The Worker names the Durable Object after its own version (`containerName`, from `CF_VERSION_METADATA`),
so every deploy and every secret or variable change starts a fresh object and container (new image, new environment, Discord commands re-registered at start): a running object keeps its
old Worker code, so it can't replace its own container. Before starting its container an object claims ownership through the fixed-name registry object `api-registry` (`deploy/cloudflare/src/handover.ts`), which calls `retire()` on the previous owner to destroy its container, so two versions' background jobs don't overlap; the last claimant wins (rollbacks work) and a failed stop is retried every minute without blocking the new container. Keep `claimOwnership` and `retire` compatible, since the objects they reach may still run older code. For Discord, the Worker checks the Ed25519 signature itself (`DISCORD_PUBLIC_KEY`), answers PING, and while the container is cold answers a slash command with a deferred reply and hands it to the container with `X-Deferred-Interaction: 1`, whose controller then edits that reply; `/apply` is answered by the Worker itself with the modal (`deploy/discord/apply-modal.json`, the one definition the API embeds too, so the two can't drift), and the modal submit (deferred reply) and Approve/Decline buttons (deferred update, review message untouched) are handed to the container the same way; the controller sends a refusal to a button press as an ephemeral follow-up, never as an edit of the review message. `ApiContainer.replaceIfOutdated` replaces a running container after a Worker version change, and
`ensureCurrentBuild` then checks that the container's `GET /build-id` (the commit CI wrote to
`build-id.txt` before building the image) equals the Worker's `BUILD_ID` (`wrangler deploy --var`),
replacing it when it doesn't, at most every 5 minutes for 30 minutes after the first mismatch (the image can arrive after the Worker) (never bump a name by hand); a container that never becomes healthy is destroyed
and restarted, at most 3 failed starts in a row per minute, and the 503 body carries the reason. Configuration reaches the container as environment variables when it starts
(`ApiContainer.containerEnv` in `deploy/cloudflare/src/index.ts`): a new required config key
needs a Worker secret and an entry there.

## Layering

Strict one-directional Clean/Onion layering; inner layers never reference outer ones:

```
Domain  ←  Contracts  ←  Infrastructure  ←  Operations  ←  Api
```

`Api/Program.cs` is the composition root and the source of truth for what is wired.

- There is no separate bot host: Discord calls `POST discord/interactions` (`Api/Discord/`).
- `web/` is a standalone npm project, not in `RngHelpdesk.slnx`; `dotnet build`/`test` never touch it.

## Event sourcing / CQRS

- `User` is the only aggregate. Behavior methods validate invariants (throwing `DomainException`)
  then `RaiseDomainEvent(...)`, which applies the event and queues it as uncommitted.
- **No snapshotting**: every load replays the full stream via `User.Rehydrate`.
- Domain events have a static `Create(...)` factory and a `[JsonConstructor]` ctor for
  deserialization. Every ctor parameter must match a property by name (ignoring case) and type, or
  rebuilding stored events fails and the API cannot start; `EventDeserializationTests` checks every event.
- Role changes bypass the aggregate: `IUserRoleService.ChangeRoleAsync` appends a
  `UserAppRoleChangedEvent` (an `IApplicationEvent`) straight to the event store.
  `IApplicationEvent` is for administrative/cross-cutting events; `IDomainEvent` is for events that
  change the aggregate's own invariants.
- Handlers implement `ICommandHandler` or `IQueryHandler` (ADR 0001), are async and take a
  `CancellationToken`; copy an existing one.
- Command handlers: `repository.GetByIdAsync` → behavior method → `repository.SaveAsync(user)`
  (returns new events) → `eventDispatcher.Dispatch(events)` (synchronous), wrapped in
  `CommandHandler.ExecuteAsync(...)`, which turns exceptions into `CommandResult`
  (`Success`/`Failure`/`NotFound`) and logs every exception except not-found. `LinkRunescapeAccountHandler` is the only one that runs
  FluentValidation inline.
- Query handlers read a projection's read-store interface and map to a Contracts view, returning
  `QueryResult<T>`.
- Projections are singleton, dictionary-backed read models implementing `IProjectionState` plus one
  `IProjectionHandler<TEvent>` per event. `SynchronousEventDispatcher` and `ProjectionRunner` must
  receive the **same singleton instances** the read-store interfaces resolve to
  (`GetProjectionInstances` in `Program.cs`). Keep that sharing when adding a projection.

## Runtime reality

- **Durable (Postgres)**: the event store, user repository, rank thresholds (read provider and
  write repository), credentials (`identity.auth_users`, keyed by member id) with their sign-in name
  history (`identity.sign_in_name_changes`), the single Dink config document (`dink.dink_config`), the Dink ingest tables (`dink.ingest_token`, `primary_webhook`, `type_webhooks`, `account_bindings`, `request_log`, `big_drops`, `item_icons`), and projection checkpoints.
  `PostgresEventStore`, `PostgresUserRepository` and the checkpoint store use raw SQL via
  `NpgsqlDataSource` (ADR 0005); thresholds and credentials go through EF Core `AppDbContext`.
  Everything that depends on `AppDbContext` is registered scoped.
- **In memory, rebuilt on startup**: the four projections. This is the intended long-term design,
  not a stopgap. At startup `ProjectionRunner` replays the event store into each projection from its
  last checkpoint (or from 0 if the projection is empty) before requests are served; live requests
  reach the same instances through `SynchronousEventDispatcher`.
- A projection handler that throws during replay is caught, logged and skipped, but the checkpoint still
  advances, so a poison event is permanently missed by that one projection (no retry/dead-letter).
  A stored event that cannot be read (unknown type or deserialization failure) is treated the same
  way: logged with its stream, version, position and type, skipped, and startup continues.
- `RankResolver` is a singleton seeded from a threshold snapshot taken once at startup (before
  `builder.Build()`). Every threshold write (`RankThresholdsController`) ends with
  `IRankReloader.ReloadAsync`, which refreshes the resolver from the database and has each
  `IRankDependentProjection` (`UserSummaryProjection`, `PointHistoryProjection`) recompute its cached
  ranks, so changes apply with no restart. A new projection that caches ranks must implement that
  interface and be registered as one. `UpdateRankThresholdHandler` keeps point-rank thresholds unique and the lowest at 0; staff-rank guides are unconstrained.
- Nothing calls `Database.Migrate()` at runtime; migrations are applied by hand, locally
  (`docs/dev/local-setup.md`) and in production (`docs/dev/deploy-cloudflare.md`). The deploy workflow
  (`.github/scripts/check-migrations.sh`) fails before `wrangler deploy` if any migration class in
  `RngHelpdesk.Infrastructure/Migrations` is missing from production's `__EFMigrationsHistory`, so a
  migration's SQL must insert its id there and be run before merging.
- Development startup seeds an Owner user and `admin`/`password` credentials. Both halves are
  idempotent.
- Outside Development, `StartupConfiguration.Validate` (`Api/Startup/`) refuses to start if
  `Jwt:Key` or `ConnectionStrings:RngHelpdeskDB` is missing or still the committed placeholder in
  `appsettings.json`, or the key is under 32 bytes. Keep its placeholder constants in sync if those
  committed values change.
- First-Owner bootstrap (any environment): when `Bootstrap:OwnerDiscordId`, `Bootstrap:OwnerUsername`
  and `Bootstrap:OwnerPassword` are all set, `OwnerBootstrapper` creates that user as `Owner` with
  must-change-password credentials, once; if the user already exists it does nothing, so restarts
  never reset the password. Setting only some of the keys fails startup. Never log the password.

## API conventions

- Controllers map `CommandResult`/`QueryResult` to `Ok`/`NotFound`/`BadRequest`/`NoContent`, either
  with a `switch` on `ResultStatus` or an `if (!result.Success)` check. Match the style already in
  the controller you are editing.
- Roles and ranks: `AppRole` values are persisted in stored events, so never renumber them; compare
  roles with `AppRole.Authority()`, never by numeric order. Staff roles are Administrator, Onyx,
  Zenyte, DeputyOwner (identical access) and Owner; `SiteAdministrator` is a hidden Owner-level
  role. `RankHelper` shows it as `Rank.Administrator`; `AppRole.VisibleTo(viewer)` masks it as
  Administrator for everyone but another Site Administrator (`/auth/me` is the one place a Site
  Administrator sees their own role), and handlers treat it as non-existent to others. Point ranks
  are rows in `points.rank_thresholds` with a stable generated `Id` and an editable `Name` (seeded
  Bronze to Dragonstone, ids 1 to 12) and order by points; staff ranks (`StaffRank`, Administrator
  to Owner) are fixed in code and also have a row (`IsStaff`), but `RankResolver` ignores those, so
  points never earn one. A rank travels as `RankRef(Id?, Name)`: point ranks by id, staff ranks with a
  null id; compare with `IsSameRank`, never by name. `PUT rankthresholds/{id}` edits a point rank,
  `PUT rankthresholds/staff/{name}` a staff guide. The whole `RankThresholdsController` (read
  included) and its web page are `OwnerOnly`, like Dink; other admins keep user management. Add (`POST rankthresholds`), rename (`PUT rankthresholds/{id}/name`) and delete
  (`DELETE rankthresholds/{id}`) point ranks: names are unique ignoring case, at most 50 characters,
  and never a staff rank name; the lowest point rank cannot be deleted, and members of a deleted rank
  resolve to the next lower one. Point ranks also carry an optional preset icon (`RankRef.Icon`, column `IconName`; the curated lucide names are `RankIcons.All`, mirrored in `web/src/lib/rankIcons.ts`): `PUT rankthresholds/{id}/icon` (Owner-level, live reload) sets one, blank clears it back to the default gem, an unknown name is a 400; staff ranks keep the key and have no icon. Public endpoints list point ranks only. `UpdateRankThresholdHandler` re-checks Owner-level only for
  staff-rank thresholds; the point-rank gate is the controller policy. `ChangeUserRoleHandler` lets only Owner-level actors change roles, via
  `PUT admin/{id}/role`; only a Site Administrator may assign or remove `SiteAdministrator`; the
  Owner role is never assigned there.
- Auth policies (`Security/AuthPolicies.cs`): `AdminPlus` (every staff role),
  `OwnerOnly` (Owner and Site Administrator). Use `User.GetUserId()`
  (`Api/Helpers/ClaimsPrincipalExtensions`) for the acting user's id.
- JWT: tokens expire after 8 hours, and expiry is enforced everywhere except Development
  (`StartupConfiguration.JwtValidationParameters`), where long-lived local sessions are deliberate.
  Login returns 401 for bad credentials, 403 for a deactivated member, 410 when the password is
  right for a member who gave that sign-in name up in the last 30 days, and 429 when the login
  rate limit is hit; the login page relies on that split to show the right message. Tokens carry only `NameIdentifier` and `Role`: the sign-in
  name can change while a token is live, so anything needing it looks it up by member id. The UI
  gets authorization state from `GET auth/me`, never by decoding the token.
- Sign-in names live only in the credential store, never in the event stream (ADR 0008). Members
  change their own (`PUT auth/sign-in-name`, password required); staff change those of members
  ranked strictly below them (`PUT admin/{id}/sign-in-name`). Format rules are
  `SignInNameRules` (mirrored in `web/src/auth/signInNameRules.ts`); uniqueness ignores case.
- Password reset is staff-led; there is no self-service "forgot password". Staff reset the password
  of a member ranked strictly below them (`POST admin/{id}/reset-password`): it DMs the member
  their sign-in name, a new temporary password and the site link (`CredentialDirectMessage`) and sets
  must-change-password; the response carries the password (once) only when the DM fails, with
  `directMessageSent` telling the UI which case it is, so the forced-change screen takes over at
  the member's next sign-in. The sign-in name is left alone.
- Wire format: every `ulong` (user ids, Discord snowflakes) is a JSON **string**
  (`UInt64StringJsonConverter`), because snowflakes exceed JS `Number.MAX_SAFE_INTEGER`; reads accept
  strings or numbers. Enums are strings. Tests and Bruno bodies use string ids. See ADR 0007.
- `GET dink/config` (`DinkConfigController`) is anonymous because Dink fetches one URL with no credentials; it returns the stored JSON verbatim (`{}` until saved). `PUT dink/config` takes the raw JSON body, `OwnerOnly` and re-checked in `SaveDinkConfigHandler`; invalid JSON or over 256 KB is a 400.
- `POST dink/ingest/{token}` (`DinkIngestController`) is anonymous and relays Dink notifications to Discord. `IngestDinkNotificationHandler` checks in order: URL token (only its SHA-256 is stored; none issued means every request is rejected), payload (`type`, `playerName`, `dinkAccountHash`), RSN linked to an active member, per-RSN rate limit (`DinkRsnRateLimiter`, in memory), then the hash (bound to the RSN on first use). Every request is appended to `dink.request_log` (payload JSON kept forever, never screenshots) and a rejected one never reaches Discord. Routing is a fixed, code-defined list of Dink payload types (`DinkTypes.All`; update it in code when Dink changes). It leaves out the metadata handler's `LOGIN`, `LOGOUT`, `TOA_UNIQUE` and `GROUP_BANK_CONTENTS` on purpose, so a request carrying one (once its token is valid) is answered 204 and thrown away with no log row, relay, rate-limit or hash binding (`DinkTypes.IsDiscarded`). One Primary webhook (`dink.primary_webhook`) takes every type unless the type has its own override in `dink.type_webhooks`; a blank override means "use Primary" (`DinkRouting.Resolve`), and a per-type `Drop` flag switches a type off. A dropped type, a type with neither override nor Primary, or a type not in the list is logged as accepted and never sent. Webhook URLs must be Discord ones (`DiscordWebhookUrl`). A failed relay is retried (3 attempts) before a 502. An accepted `LOOT` request (relayed, or switched off) also feeds the landing page's big drops: `BigDropRecorder` reads `extra.items` and `extra.source` from the payload, stores every item whose stack (`quantity` × `priceEach`) is at least `BigDrops.MinimumStackValue` (1M gp) in `dink.big_drops`, and downloads the icon of any item without one into `dink.item_icons` (OSRS Wiki by item name, else the RuneLite icon cache by item id; 5 s timeout), also lazily for backfilled drops when `GET public/big-drops` finds no stored icon. A failed recording or icon download never fails ingest. `GET public/loot-hiscores` (anonymous; `GetPublicLootHiscoresHandler`) lists this calendar month's (UTC) top 3 members by best single stack from `dink.big_drops`, one entry per member (a member's RSNs count together), ties to the earlier drop, same fields as big drops; the landing section below Big Drops is left out when it is empty. `GET public/death-hiscores` (anonymous; `GetPublicDeathHiscoresHandler`) lists this calendar month's (UTC, `MonthWindow`) top 5 members by accepted `DEATH` requests in `dink.request_log` (counted even when the type is switched off; rejected ones never; a member's RSNs count together; a tie goes to whoever reached the count first); members with no deaths are left out, so the landing section below the loot hiscores is left out when it is empty. Each entry carries `topKiller { name, imageUrl, deaths }` from the payload's `extra.isPvp`, `killerNpcId` and `killerName`: all PvP deaths are one bucket shown as the NPC "Pete Kayer", otherwise deaths are counted by NPC id (name when there is no id), deaths with no named killer are ignored, and a tie goes to the killer reached first. The NPC image is downloaded from the OSRS Wiki by name (5 s timeout) into `dink.npc_images` (key = lower-cased name) when the endpoint first needs it, never failing the request; `imageUrl` is `/public/npcs/{key}/image` (anonymous) once stored, else the wiki URL, and the page falls back to a skull. `GET public/clog-hiscores` (anonymous; `GetPublicClogHiscoresHandler`) lists this calendar month's (UTC) top 3 members by their rarest collection log item, one entry per member (RSNs together), ties to the earlier log: it reads accepted `COLLECTION` requests in `dink.request_log` (counted even when the type is switched off), takes `extra.itemId` (else `extra.itemName`) and `extra.dropperName`, and ranks by the lowest `CompletionPercent` (% of players who have it) in `dink.clog_rarity`; an item with no rarity row is skipped. `ClogRarityWorker` (startup, then hourly) runs `ClogRarityRefresher`, which replaces that table from osrs-collection-log-data's `collection-log.json` (`HttpClogRarityFetcher`, `ClogRarityJson`) when it is empty or a week old; a failed fetch logs and keeps the old rows. The icon is the stored item icon, fetched lazily as for big drops. The landing page shows the clog, loot and death boards as stacked subsections of one "Highlights from {Month}, {Year}" section (`Highlights.tsx`), leaving out empty boards and the section when all are empty. `GET public/big-drops` (the latest 3, with RSN, current rank, no ids) and `GET public/items/{itemId}/icon` are anonymous; the page falls back to the wiki image, then the RuneLite icon cache, then a loot-bag icon, when an icon isn't stored. Outcomes map to 204, 404 (bad token), 400, 403, 429 and 502 in the controller; the per-IP limit is the `dink-ingest` rate-limiter policy. `DinkRoutingController` is `OwnerOnly`, re-checked in each handler: `GET dink/routing` (Primary plus every type, webhooks masked), `PUT dink/routing/primary` (set or clear Primary), `PUT dink/routing/types/{type}` (`webhookUrl` override, blank = Primary, and `drop`), `GET dink/token` (exists and last rotated), `POST dink/token/rotate` (returns the new token once) and `GET dink/log` (paged, newest first; filters `outcome` (a `DinkIngestOutcome` name), `type`, `rsn`, `from`, `to`; each entry carries its payload JSON). The UI is one tabbed page, `/admin/dink` (`web/src/pages/admin/DinkAdminPage.tsx`: Config, Token, Webhooks, Request log), shown to Owner-level staff only.
- `POST discord/interactions` (`DiscordInteractionsController`) is anonymous; Discord's Ed25519 signature over timestamp + body, checked against `Discord:PublicKey`, is the credential (401 if missing or wrong). It answers PING and slash commands within Discord's 3 s limit, with ephemeral replies. If `Discord:PublicKey`, `Discord:ApplicationId` or `Discord:BotToken` is unset the endpoint is 404 and startup is unaffected. The caller's Discord id is the member id; unlinked or deactivated callers get a refusal. Commands are the `DiscordCommands.All` list; a `DiscordCommand` with `OwnerOnly` is gated on the member's site role (`HasOwnerAccess`), never Discord permissions. `DiscordCommandRegistrationService` bulk-overwrites the global commands at startup in the background and only logs on failure. `/whoami` shows RSNs, rank, points and role (`AppRole.VisibleTo`). The three keys reach the container via `containerEnv`. `/export` (`OwnerOnly`) acknowledges with a deferred ephemeral reply, then `ExportCommandRunner` builds the members CSV from the projections (`MembersCsv`: UTF-8 BOM, one row per member incl. deactivated, points descending, Site Administrator shown as Administrator, leading `= + - @` prefixed with `'`) and DMs it through `IDiscordDirectMessenger` (bot token REST, never a channel), then edits the reply with the outcome. `POST export/monthly` (`ExportController`, anonymous) needs header `X-Export-Key` equal to `Export:TriggerKey` (constant-time compare; unset key or unconfigured Discord = 404, wrong key = 401) and DMs the file to every active Owner and Site Administrator; one failed DM doesn't stop the rest. `.github/workflows/monthly-members-export.yml` calls it on the 1st at 14:00 UTC and by hand, using the GitHub secret `EXPORT_TRIGGER_KEY`; the same value is the Worker secret `EXPORT_TRIGGER_KEY` (passed through `containerEnv`).
  `/apply` is the one command open to non-members (`DiscordApplicationFlow`, `Api/Discord/Applications/`), on only while `Discord:ReviewChannelId` (secret `DISCORD_REVIEW_CHANNEL_ID`) is set. A modal (RSNs one per line, favorite boss, interests select, how they found us) is answered with a deferred reply; the rest runs in `IDiscordBackground`: RSN format, not already linked, and present on the OSRS hiscores (`IHiscoresClient`), then the application is stored pending in `discord.applications` (one pending per Discord id, a unique filtered index) and posted to the review channel with Approve/Decline buttons (`apply:approve:{id}`, `apply:decline:{id}`). A press is trusted only when its Discord id maps to an active member with any staff role (`AppRole.IsStaff`), not on channel permissions; Approve runs `CreateUserHandler` (acting user = the reviewer) and both decisions DM the applicant through the bot; the approval DM carries the sign-in name, temporary password and site link (`CredentialDirectMessage`, reusable for other credential DMs), and the reviewer never sees the password unless the DM fails, in which case an ephemeral follow-up shows it once. Passwords are never logged, only the DM outcome. The landing page's join steps (`web/src/config/clan.ts`) describe this flow.
  `/request-points` (`DiscordPointRequestFlow`, `Api/Discord/PointRequests/`) lets an active member ask for clan points for something the site doesn't count: a required description (500 characters) and a required image attachment, answered with a deferred reply, then in `IDiscordBackground`: at most 3 pending per member, the image downloaded from Discord's CDN (images under 8 MB only) and stored as a row in `discord.point_requests` (kept forever: description, status, points, decline reason, reviewer, review message id, the bot's re-posted image URL). It is posted to the same review channel as `/apply` (`Discord:ReviewChannelId`; off while unset) with the screenshot re-posted as a bot attachment, so it never depends on CDN link expiry, plus Approve/Decline buttons (`points:approve:{id}`, `points:decline:{id}`). A press opens a modal (points, default 2; or a required reason), trusted only from an active member with any staff role; the modal submit claims the decision (`IPointRequestStore.TryDecideAsync`, so it happens once), then Approve applies `AddPointsToUserHandler` with the reviewer as acting user (on failure the request is reopened); the approval DM is the shared points DM below, and a decline DM is sent by the flow (a failed decline DM is noted on the review message and never undoes the decision). The Worker can't open a modal while the container is cold, so it answers a press then with "press again" and warms the container; the command and the modal submit are deferred as usual.
- Points DMs: every addition of clan points DMs the member through `IPointsAwardNotifier` (`Operations/Points`; `DiscordPointsAwardNotifier` in `Api/Discord` sends "You earned N clan points: {reason}. You now have X points ({rank})." from the bot), called after the points are saved by `AddPointsToUserHandler` (staff adds, approved `/request-points`) and `EventLifecycle` (event results). A new source of points must call it too. It never throws: a failed or unconfigured DM is logged and the award stands. Deductions don't DM.
- Monthly activity points (`ActivityPointsWorker`, hourly, runs `ActivityPointsRunner`): once a UTC month has ended and has no row in `points.activity_runs`, each active member's best single RSN overall XP gain for that month (`IWomClient.GetOverallGainedAsync`, WOM's `players/{name}/gained`; an untracked player counts as 0; calls are paced for WOM's rate limit) is compared with the minimum, and members at or above it get the points through `AddPointsToUserHandler` (so each gets the points DM, reason "monthly activity, {Month Year}"). A per-member row in `points.activity_awards` (primary key month + member) is claimed before the points are applied, so a restart never pays twice; if WOM fails the run stops and the next hour starts again, and the month is marked done only after every member was judged. The acting user is the Owner-level member who last saved the settings, else the oldest active Owner. Settings (`points.activity_settings`, one row; defaults 150,000 XP and 5 points; both at least 1) are `GET`/`PUT activity-points/settings` (`ActivityPointsController`, `OwnerOnly`, re-checked in the handlers) with the UI at `/admin/activity-points` (Owner-level staff only).
- Recent changes (`RecentChangesController`, `GET recent-changes/points?take=`, any staff role, re-checked in `GetRecentPointChangesHandler`): the newest clan point changes across all members (not role changes), read from `PointHistoryProjection` (`GetRecentPointChangesAsync`), each labelled `Activity` (reason starts "monthly activity"), `Event` ("Event:") or `Other`, with the member's first RSN and rank before/after. The UI is `/admin/recent-changes` (`RecentChangesPage.tsx`, source filter), in the admin menu for all staff.
- Monthly newsletter (`NewslettersController`, `newsletters`, `OwnerOnly` and re-checked in each handler; Contracts `Newsletters/`, Operations `Newsletters/`): one row per UTC month in `discord.newsletters` (EF, not event sourced; the month is the primary key; status `Draft`/`Posted`). `NewsletterDraftWorker` (hourly) runs `NewsletterDraftRunner`, which creates the previous month's draft once if none exists (so a restart or a late start never makes two) and does nothing while `Discord:NewsChannelId` (Worker secret `DISCORD_NEWS_CHANNEL_ID`, via `containerEnv`) is unset. `NewsletterDraftBuilder` writes the markdown once: the month's Completed events (by end time), then the clog, loot and death boards computed for that month by passing `Month` to the same three public hiscores handlers; empty boards are left out. Staff then own the text (`PUT newsletters/{yyyy-MM-dd}`, title up to 256 and body up to 20,000 characters; drafts only). `POST newsletters/{month}/post` sends one embed (title + description, `DiscordNewsletterPoster` over `IDiscordApi`, bot token REST) and is refused when the body is over 4096 characters (Discord's description limit), empty, or the channel is unset; a Discord failure leaves the draft for a retry. A posted newsletter is read-only (the store only updates rows still `Draft`). The UI is `/admin/newsletter` (`NewsletterPage.tsx`: month list, editor with character counter, Discord preview, confirm on submit), Owner-level staff only.
- Clan events (`EventsController`, `events/...`; Domain `ClanEvent`, Operations `Events/`) are plain Postgres rows, not event sourced (`IClanEventStore`, EF). Any signed-in member lists, reads and joins/leaves (`POST`/`DELETE events/{id}/enroll`); any staff role creates, edits and cancels (`POST events`, `PUT events/{id}`, `POST events/{id}/cancel`; handlers re-check `IsStaff`). Categories `XpRace` (optional target), `Skilling`, `Bossing` (timed, most gained); the end is always required and the event always runs to it, a target only orders places (reached first, in order of reaching, then by gain). Lifecycle `Upcoming`, `Live`, `Finalizing`, `Completed`, `Cancelled`, advanced every minute by `EventLifecycleWorker` -> `EventLifecycle.AdvanceAsync`: creating or saving an `AutoEnroll` event enrolls every active member at once and the start enrolls newcomers (else members opt in), the end moves to `Finalizing`, and only when `IEventProgressSource.GetFinalDataAsync` returns data are results stored (`EventScoring`: qualify with the minimum gain or by reaching the target, ties share a place and the next is skipped, participation plus a 1st/2nd/3rd bonus; defaults 10 points, +10/+20/+30 for 3rd/2nd/1st, minimum gain 50k (10 kills for Bossing)), points applied once per member (`AddClanPoints`, acting user = the event's creator, `PointsAppliedUtc` guards repeats) and the event completed. Cancelling awards nothing. The event form picks bosses and skills from fixed lists in `web/src/lib/womMetrics.ts` (update it when OSRS adds a boss), stored as the same list of metric names. The staff UI is `/admin/events` (list, cancel) plus `/admin/events/new` and `/admin/events/:id` (`web/src/pages/admin/EventsPage.tsx`, `EventEditorPage.tsx`); a live event's start, metrics, target and enrollment are locked in the form, matching the domain. The site owns events and mirrors them to Wise Old Man (`WomSync`, run at the end of every lifecycle tick): one WOM competition per event holding all its metrics (lowercase snake_case ids, `WomMetrics.Normalize`, sent as `metrics`), participants are every RSN of the enrolled members (every active member's for an upcoming auto-enroll event), created, edited in place when its hash changes (metrics included) and deleted when the event is cancelled. An open event that still has several competitions keeps the first (`WomLink.Primary`), which takes every metric, and the others are then deleted. Links, verification codes (never exposed) and the last error live in `events.wom_competitions` (its `Metric` column only identifies the row); a failure is stored, retried every 5 minutes and shown as `EventView.WomWarning`, and never stops the event. In the last 10 minutes of a live event participants are refreshed (`update-all`). The final-data source is `WomEventProgressSource`: it reads the gains in the event's metrics from that competition (`?metrics=`), sums them per member across RSNs and metrics, and for a target race finds the moment the target was reached in the player's snapshot timeline; it returns null (event stays `Finalizing`) while WOM is unreachable or the event has no competition. `IWomClient` is `HttpWomClient` (`https://api.wiseoldman.net/v2/`); optional `Wom:ApiKey` (sent as `x-api-key`) and `Wom:GroupId` + `Wom:GroupVerificationCode` (Worker secrets `WOM_API_KEY`, `WOM_GROUP_ID`, `WOM_GROUP_VERIFICATION_CODE`) link competitions to the clan's group, in which case no participant list is sent (the group's members are covered) and final data counts only enrolled members. Edits, deletes and `update-all` then send the group's code as `verificationCode` (WOM refuses the competition's own code for group competitions), falling back to the stored code if WOM refuses the group's.
- Rank sync (`GET admin/rank-sync`, `RankSyncController`, any staff role; `GetRankSyncHandler`): reads the clan's Wise Old Man group (`IWomClient.GetGroupMembersAsync`, `groups/{id}` memberships; needs `Wom:GroupId` + code, else `configured: false`) and lists active members whose site rank differs from their group role. Names match after lower-casing and dropping spaces/underscores (`deputy_owner` = Deputy Owner); a member is compared on the first RSN found in the group. Status `NeedsRankUp` (site above clan, by threshold order then staff order), `ClanRankHigher`, `Mismatch` (a name outside the known order) or `NotInGroup` (not counted as a difference). The web shows it at `/admin/rank-sync` and as a banner on the admin dashboard. Not run against live WOM: if it errors, read the message first.
- Discord events (`DiscordEventSync`, run at the end of every lifecycle tick after `WomSync`; `IDiscordEventClient` is `HttpDiscordEventClient`, bot token REST, no gateway) are on only while `Discord:GuildId` (secret `DISCORD_GUILD_ID`) is set; the bot needs Manage Events there. An upcoming event gets an external Discord scheduled event card (not created once its start has passed; there are no channel posts) whose location is its Wise Old Man competition URL when one exists, else "Old School RuneScape"; it is edited when its name, description, end, location or (before it starts) start change, and deleted when the event is cancelled. State lives in `events.discord_events`; a failure is stored, retried every 5 minutes and never stops the event.
- Members-only event pages (web): `/events` (dashboard of live, upcoming, finalizing and past events, with join/leave) and `/events/:id` sit behind `RequireAuth`; a visitor is sent to `/login?next=`, which shows "only visible to members". The members menu lists Events. The landing page's current-event card reads `GET public/current-event` (`PublicEventController`, anonymous): the Live event ending soonest, with its top three (place, RSN, gain; no ids) from `IEventProgressSource` scored by `EventScoring`, cached 60 s; no Live event means `event: null` and the card is left out.
- Guides wiki (`GuidesController`, `guides/...`; Contracts `Guides/`, Operations `Guides/`) is plain Postgres (`IGuideStore`, EF, schema `guides`: `sections`, `pages`, `page_versions`, `settings`, `display_names`), not event sourced. For now the whole controller is `OwnerOnly` (Owner and Site Administrator; the web routes sit behind `RequireOwner` and the menu entry shows only to them), hiding the feature from everyone else; the handlers still re-check member access. To reopen it to members, switch the controller back to `[Authorize]` and drop `RequireOwner`/the menu check. Editing (create, save, revert, move between sections) needs staff or the Owner-set minimum point rank, stored by id (`PUT guides/settings/minimum-rank`, Owner-level; unset or deleted means Mithril, else the lowest rank); staff-only: sections (add, rename, reorder, delete when no page uses it), lock/unlock, archive/restore (`POST guides/{id}/lock|unlock|archive|restore`). A locked page is staff-edit only; an archived page is hidden from members, cannot be edited and keeps its name reserved. One name space for guides and concepts, unique ignoring case (`NormalizedName`); a concept has no section and is not listed. Body is markdown stored raw (max 100,000 characters), rendered in the web with `react-markdown` (raw HTML shows as text, images are dropped). Every save inserts a `page_versions` row (never deleted); revert (`POST guides/{id}/revert`) saves an old text as a new version. A save carries `baseVersion`; `IGuideStore.TryAddVersionAsync` moves `CurrentVersion` only from that version, else `ResultStatus.Conflict` becomes a 409 whose body is `{ error, current }`. Authors show as the member's display name (`PUT guides/display-name`, one of their RSNs; default first RSN). `linkedFrom` lists live pages whose current text links to the page by markdown link `](/guides/{id})` or by `[[Name]]`/`[[Name|text]]` (`GuideLinks`, mirrored in `web/src/lib/wikiLinks.ts`; code spans and fences are ignored). `[[ ]]` targets are stored as normalized names in `guides.page_links` (rewritten on every save), so renames and archives need no update. `GET guides/names` (any active member) lists every live page's id, name and kind: the web resolves links against it, blue for a live page and red otherwise (an archived target is red); a member who may edit gets a create dialog from a red link and lands in the new page's editor, and the editor closes a typed `[[` with `]]`, suggests guides and concepts, and, for a name with no page, offers "Create … as a guide or concept" (the new-page dialog, which stays in the editor and completes the link) (`PageEditor.tsx`). The editor's "Embed pic" button searches items with `GET guides/items/search?q=` (any active member, rate limited 30/min per member, `SearchGuideItemsHandler`): `WikiItemCatalog` matches names in the OSRS Wiki price mapping (`prices.runescape.wiki`, cached a day), each hit's icon is downloaded into `dink.item_icons` if missing (a hit whose icon can't be had is dropped), and the editor inserts `![Name](/public/items/{id}/icon)`; the web renders only that image form (`web/src/lib/itemPic.ts`). Typing `:name` in the editor (a colon that starts a word, then at least two letters; `openItemQuery`) opens an overlay of the same search: arrows move, Tab accepts and inserts the full name plus the picture, Esc dismisses, Enter and typing are never taken. A name nothing matches offers "Pick an icon for ...", which saves a shared name-to-icon link (`PUT guides/items/links`, any editor, `SaveGuideItemLinkHandler`; row in `guides.item_links`, key = lower-cased name, the icon must already be stored); `GET guides/items/search` puts matching links first (`GuideItemMatch.Linked`), also while the wiki catalogue is down, and staff remove a link with `DELETE guides/items/links?name=`. The "Embed pic" dialog and the overlay show a spinner while a search runs.
- `PublicController` is `[AllowAnonymous]` and must expose only RSN/rank/points aggregates: no ids,
  no Discord data (ADR 0007).
- CORS: the `DevCors` policy reads `Cors:AllowedOrigins`; empty (the committed default) allows no
  origin, never `AllowAnyOrigin`. The web dev server goes through the Vite proxy and needs no CORS.
- Rate limiting (`ApiRateLimiting`, wired in `Program.cs`; `UseRateLimiter` runs after
  authentication so the guide item-search policy can key on the member id): a global 300 requests
  per IP per minute, plus named policies `login` (10/min on `POST auth/login`), `public` (120/min
  on `/public/*`, `GET public/current-event` and `GET dink/config`), `export` (20/min on
  `POST export/monthly`), `dink-ingest` (120/min) and `guide-item-search` (30/min per member).
  `/health`, `/build-id` and Discord interactions are exempt so container probes and Discord are
  never 429. A rejected request is 429 with `Retry-After: 60`. The Worker applies its edge
  limits first; these API limits still apply locally and behind the Worker.
- FluentValidation runs globally via auto-validation; validators live under `Api/Validators/`.

## Contracts naming

Not perfectly consistent; match the style of the folder you are in rather than fixing it globally.

- Commands mix `*Request` (classes or records) and `*Command` (records).
- Queries are `*Query` with a paired `*Response`.
- `*View` types are `sealed record`; `*Item` types are `sealed class`.
- A few files omit their namespace declaration. That is pre-existing, not a convention.

## Maintaining this file

Agents trust this file as the source of truth, so a stale claim actively misleads. When a PR
changes something described here (wires or removes a class, renames something referenced, changes
a convention), update the relevant section in the same PR. State current behaviour only; history
belongs in git and `docs/adr/`. Keep task-specific procedure in `docs/` behind a pointer.

## Agent skills

- Issue tracker: GitHub Issues for `ADCogburn/Rng-Helpdesk` via `gh`. See
  `docs/agents/issue-tracker.md`.
- Domain docs: single-context layout, `CONTEXT.md` + `docs/adr/` at the repo root. See
  `docs/agents/domain.md`.
