# Deploying to Cloudflare

Production runs as one Cloudflare Worker (`deploy/cloudflare/`) plus a Postgres database hosted
outside Cloudflare (Neon is assumed below; any Postgres works).

```
browser ──► Worker "rnghelpdesk"
              ├─ /api/*  ──► strips /api ──► Durable Object "api-<version>" ──► RngHelpdesk.Api container (:8080)
              └─ else    ──► web/dist static assets (index.html fallback for client routes)
RngHelpdesk.Api container ──► Postgres (Neon) over the internet
```

- The Worker serves the web build and forwards `/api/*` with the prefix stripped, the same rewrite
  as the Vite dev proxy. One domain, so no CORS configuration.
- The API image is built from the root `Dockerfile`. Exactly **one** container runs: every
  request goes to one Durable Object per Worker version (see **Day to day**). Don't change that: the API's projections are
  in memory, so a second instance would serve stale data.
- The container starts on the first `/api` request and sleeps after `CONTAINER_IDLE_MINUTES`
  (`wrangler.jsonc`, default 30) without traffic. A cold start is .NET boot plus full event
  replay; the Worker waits on `GET /health` before forwarding.
- TLS ends at Cloudflare. The Worker sends `X-Forwarded-Proto: https`, and the image sets
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, so `UseHttpsRedirection` doesn't redirect.
- Cloudflare's network absorbs volumetric DDoS on the custom domain. The Worker then rate-limits
  `/api` per client IP (`src/rateLimit.ts`, bindings in `wrangler.jsonc`: 300 requests per minute,
  and 10 `POST /api/auth/login` per minute) before the request reaches the container. A 429 from
  that check never starts the container. Discord interactions skip the IP limit. The API applies
  its own per-IP limits as well (`ApiRateLimiting`).
- Deploys run in GitHub Actions (`.github/workflows/deploy-cloudflare.yml`): a push to `master`
  deploys; pull requests that touch the API, web app or deploy files get a dry run.

## One-time setup

### 1. Accounts
- Cloudflare account on the **Workers Paid** plan (Containers have no free tier).
- Neon project with a database. Pick a US or EU region near your members.

### 2. Database connection string
Neon shows a URL like `postgresql://user:pass@ep-xxx.region.aws.neon.tech/neondb?sslmode=require`.
Npgsql doesn't accept URLs; convert it to keyword form:

```
Host=ep-xxx.region.aws.neon.tech;Database=neondb;Username=user;Password=pass;SSL Mode=Require
```

Use the **direct** (non-pooled) host. If Neon gives you a pooled one (`ep-xxx-pooler.region…`),
delete `-pooler` from the host name: that's the direct endpoint of the same database.
Migrations take an advisory lock that the pooler's transaction mode can't hold.

### 3. Apply migrations
Nothing migrates at runtime. From the repo root, with the connection string from step 2:

```powershell
dotnet ef database update --project RngHelpdesk.Infrastructure --startup-project RngHelpdesk.Api `
  --connection "<connection string>"
```

Pass the production string with `--connection` or set it for that one command only. Never leave it
exported or in user-secrets, or a later plain `database update` would target production.

This also seeds the rank thresholds. Repeat it whenever a PR adds a migration, **before** that
PR's code reaches `master`.

**The deploy enforces this.** Before `wrangler deploy`, the workflow
(`.github/scripts/check-migrations.sh`) compares every migration class in
`RngHelpdesk.Infrastructure/Migrations` with the rows in `"__EFMigrationsHistory"` and fails,
naming the missing ones, if any isn't applied. Nothing is deployed in that case. So when a PR adds
a migration: write its SQL so it ends by inserting the migration id into `"__EFMigrationsHistory"`
(`dotnet ef migrations script` output does), run it in Neon, then merge. If you merged first,
run the SQL and re-run the failed workflow (**Actions → Deploy to Cloudflare → Re-run**).

**Onyx and Zenyte are staff ranks, not point ranks.** The migration that removes their thresholds
makes every member who held Onyx or Zenyte by points show as Dragonstone after the API restarts.
Before deploying, assign anyone who should stay at one of those ranks the matching staff rank
(`PUT /admin/{id}/role` with `{ "role": "Onyx" }` or `"Zenyte"`), as the Owner.

**The hidden Site Administrator** is assigned by an existing Site Administrator only, with
`PUT /admin/{id}/role` and `{ "role": "SiteAdministrator" }`. To create the first one, append a
`UserAppRoleChangedEvent` with `NewRole` 6 for that member to the event store by hand, then restart
the API so the projections replay.

### 4. GitHub secrets for the deploy workflow
In the repo's **Settings → Secrets and variables → Actions**, add:

- `CLOUDFLARE_ACCOUNT_ID`: from the Cloudflare dashboard (Workers & Pages overview, right side).
- `MIGRATION_CHECK_DATABASE_URL`: a **read-only** Postgres URL
  (`postgresql://user:pass@host/db?sslmode=require`) the deploy uses to confirm migrations are
  applied before it deploys. Use the `backup_reader` role (`migrations/pr156-backup-reader-role.sql`)
  or any role that can `SELECT` from `"__EFMigrationsHistory"`; never a role that can write.
- `CLOUDFLARE_API_TOKEN`: create one under **User settings → API tokens** from the
  "Edit Cloudflare Workers" template. The template adds Zone, Account and User policies:
  - **Account policy** (pencil): include your account, and make sure its permissions include
    **Containers → Write**; add it if missing, since the deploy uploads the API image.
  - **Zone policy** (pencil): All zones, or your domain's zone.

### 5. Worker secrets
Set these before the first deploy: `wrangler deploy` refuses to run while a required secret is
missing (`secrets.required` in `wrangler.jsonc`), and setting a secret on a Worker that does not
exist yet creates a draft Worker to hold it. From `deploy/cloudflare/` (`npm ci` once), log in and set the secrets. Wrangler prompts for each
value, so it never lands in shell history:

```powershell
npx wrangler login
npx wrangler secret put JWT_KEY
npx wrangler secret put DB_CONNECTION_STRING
```

Generate the JWT key (at least 32 bytes) with:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
```

To create the first Owner, also set all three bootstrap secrets (see `OwnerBootstrapper`):

```powershell
npx wrangler secret put BOOTSTRAP_OWNER_DISCORD_ID   # your Discord user ID (snowflake)
npx wrangler secret put BOOTSTRAP_OWNER_USERNAME
npx wrangler secret put BOOTSTRAP_OWNER_PASSWORD     # temporary; you must change it at first login
```

After the first deploy (step 6), load the site and log in once so the container starts and creates the Owner, then delete the
bootstrap secrets: `npx wrangler secret delete BOOTSTRAP_OWNER_PASSWORD` (and the other two).
The bootstrap never overwrites an existing user, so leaving them is safe but pointless.

To turn on the Discord bot (slash commands), create an application in the Discord Developer Portal and set
all three (the API leaves the endpoint disabled, returning 404, unless all are set):

```powershell
npx wrangler secret put DISCORD_PUBLIC_KEY       # General Information -> Public Key
npx wrangler secret put DISCORD_APPLICATION_ID   # General Information -> Application ID
npx wrangler secret put DISCORD_BOT_TOKEN        # Bot -> Reset Token
```

To turn on `/apply`, create a private channel only admins can see, give the bot permission to view it and send
messages there, copy the channel id (Developer Mode → right-click → Copy Channel ID) and set it as a Secret:

```powershell
npx wrangler secret put DISCORD_REVIEW_CHANNEL_ID
```

To show clan events as native Discord scheduled events, give the bot **Manage Events**, copy the server id
(Developer Mode → right-click the server → Copy Server ID) and set it as a Secret. Without it those stay off:

```powershell
npx wrangler secret put DISCORD_GUILD_ID
```

To turn on the monthly newsletter, copy the id of the channel it should be posted to (the bot needs to view it and send
messages there) and set it as a Secret. Without it no drafts are created and nothing can be posted:

```powershell
npx wrangler secret put DISCORD_NEWS_CHANNEL_ID
```

Before merging the change that adds `discord.newsletters`, run `migrations/pr225-newsletters.sql` in Neon.

Before merging the change that adds `events.discord_events`, run `migrations/pr198-discord-events.sql` in Neon.

`/request-points` shares that review channel (no extra setting). Before merging the change that adds it, run `migrations/pr214-point-requests.sql` in Neon.

Before merging a change that adds `discord.applications`, run `migrations/pr140-apply-applications.sql` in Neon.

Then set the **Interactions Endpoint URL** to `https://rnghelpdesk.com/api/discord/interactions` (apex, not www;
Discord sends a signed PING when you save) and invite the bot with the `applications.commands` scope. The API
registers its commands with Discord each time the container starts. Locally, put the same keys under `Discord:` in
user-secrets.

**Members export (`/export` and the monthly DM).** `/export` needs nothing extra beyond the bot. The monthly DM is sent by the
API itself on the 1st (14:00 UTC or later, catching up if the container was asleep or down), once per month, recorded in
`discord.export_runs`: run `migrations/pr-monthly-export-runs.sql` in Neon **before merging** (it also marks January 2027,
already sent by hand, as done). The Worker's cron (14:05 UTC on the 1st-3rd) wakes the container if it is sleeping. Owners
must allow direct messages from server members. `EXPORT_TRIGGER_KEY` is optional now: it only enables `POST /api/export/monthly`,
a manual resend to every Owner that ignores the once-a-month record (set it as a Worker secret and `Export:TriggerKey` locally).

**Wise Old Man (events).** Optional; event competitions are created without any of these, but not linked to the clan's group.
Add them as Worker secrets (type Secret, not plain variables, which deploys wipe):

```powershell
npx wrangler secret put WOM_API_KEY                      # sent as x-api-key; raises the rate limit
npx wrangler secret put WOM_GROUP_ID                     # the number in the group's wiseoldman.net URL
npx wrangler secret put WOM_GROUP_VERIFICATION_CODE      # the group's verification code
```

The group id and code are both needed to link competitions (they then cover every group member; the site only counts
enrolled members). The group code also authorizes later edits and deletes of those competitions. Locally, use `Wom:ApiKey`, `Wom:GroupId` and `Wom:GroupVerificationCode` in user-secrets.

### 6. First deploy
Merge to `master`, or run the workflow by hand (**Actions → Deploy to Cloudflare → Run
workflow**). The first container rollout can take a few minutes to start answering.

### 7. Custom domain (optional)
Dashboard → **Workers & Pages → rnghelpdesk → Settings → Domains & Routes → Add → Custom domain**.
`workers_dev` and `preview_urls` are off in `wrangler.jsonc`, so the custom domain is the only
address; the site is unreachable until one is attached.

## Day to day

- **Deploy:** merge a PR into `master`. Apply any new migrations first (step 3); the deploy job fails if you didn't.
- **Every Worker version starts a new container.** The Durable Object is named `api-<first 12
  chars of the Worker version id>`, so a deploy, `wrangler secret put` or a variable change cold-starts
  a container on the new image and environment on its first request (a running object keeps the
  Worker code it was created with, which is why replacing in place failed). A rollback also changes
  the version, so it starts a container too. Old object names stay listed in the dashboard; cleanup is optional.
- **The previous container is stopped.** An old container gets no requests but would keep running
  background jobs (event sync, points) on the same database. Before an object starts its container it
  claims ownership in the registry object `api-registry`, which calls `retire()` on the previous owner
  and destroys its container (Worker log: `Another Worker version took over`). The last claimant wins,
  which covers rollbacks. If the stop fails the new container starts anyway and retries every minute.
  Containers started before this handover existed are unknown to the registry: stop any that are
  still running under **Containers → instances**.
- **Discord cold starts.** Discord allows a slash command 3 seconds, a cold container needs longer.
  The Worker verifies Discord's signature, and while the container is not warm answers `/whoami` and
  `/export` with a "thinking" reply, then the container edits it; `/apply` and buttons get a
  "starting up, try again" message. A container registers the slash commands when it starts (4 tries).
- **The Worker verifies the container.** After a replace the Worker
  compares the container's `GET /build-id` with the commit CI deployed (`BUILD_ID`) and replaces a
  container on an older image, retrying every 5 minutes for 30 minutes since the image can land after the Worker (Worker log: `API container runs build …`). Local `docker build`
  images report `dev`; leaving `BUILD_ID` empty skips the check.
- **Replacement details.** `ApiContainer.replaceIfOutdated` stops a container
  that an older Worker version started, so there is no name to bump. A container that never
  answers `/health` is destroyed, and after 3 failed starts in a row the Worker waits 60 s before
  trying again. The 503 body says why (exit result, last probe error); the container's own log
  (**Containers → instance → Logs**) has the startup exception. If a deploy still looks stale,
  check the `ApiContainer starting: …` line in the Worker log.
- **Rank threshold edits only take effect when the container starts.** The running container
  keeps the thresholds it loaded until it sleeps (no traffic for `CONTAINER_IDLE_MINUTES`) or the
  next deploy.
- **Logs:** dashboard → **Workers & Pages → rnghelpdesk → Observability** for the Worker, and the
  **Containers** page for the API's output (kept 7 days). The API logs one JSON line per entry;
  unexpected command exceptions and skipped projection events are logged at `Error`.
- **Roll back the Worker:** `npx wrangler rollback` in `deploy/cloudflare/`. Database changes are
  not rolled back.

## Deploying from your own machine

Possible, but Wrangler builds the image with the Docker CLI and buildx (it passes `--load` and
`--provenance=false`). **Podman doesn't accept those flags**, so use Docker Desktop:

```powershell
cd deploy/cloudflare
npm ci
npm run deploy      # builds web/, then wrangler deploy
```

`npm run check` does the same as a dry run, `npm run typecheck` checks the Worker only and `npm test` runs its tests.

## Testing the image locally

```powershell
podman build -t rnghelpdesk-api:local .
podman run --rm -p 58080:8080 -e "Jwt__Key=<32+ chars>" `
  -e "ConnectionStrings__RngHelpdeskDB=Host=host.containers.internal;Database=rnghelpdesk_dev;Username=rnghelpdesk_app;Password=rnghelpdesk_dev_password" `
  rnghelpdesk-api:local
```

Then `GET http://localhost:58080/health` should return `Healthy`. Send `X-Forwarded-Proto: https`
on other requests, as the Worker does.

## Reading cold-start timings

Worker logs ("Cold start: ..." and "API container ready after ... ms") give the container boot-to-healthy
time. The container's own log (Cloudflare Compute > Containers > instance > Logs) has the "Startup: ..."
lines: host built, projection replay duration, and listening, each in ms since process start.
