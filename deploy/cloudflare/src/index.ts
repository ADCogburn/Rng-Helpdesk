// Cloudflare Worker for RngHelpdesk. Two jobs:
//  1. Serve the built web app (web/dist) as static assets with SPA fallback. wrangler.jsonc routes
//     everything except /api/* straight to the assets, so the Worker only sees API traffic.
//  2. Forward /api/* to the RngHelpdesk.Api container with the /api prefix stripped, the same
//     rewrite the Vite dev proxy does (web/vite.config.ts).
//
// The API keeps its read models in memory, so exactly one container may run: every request goes
// to the single Durable Object named "api", which owns the one container.

import { DurableObject } from 'cloudflare:workers'
import applyModal from '../../discord/apply-modal.json'
import { handOver, serialQueue, type HandoverState } from './handover'
import { enforceApiRateLimit } from './rateLimit'

const API_PORT = 8080
// Every request goes to one Durable Object, which owns the one container. The object is named
// after the Worker version (CF_VERSION_METADATA.id), so every new version starts a fresh object and
// therefore a fresh container: a code deploy gets the new image, and a secret or variable change
// (which is also a new version) gets the new environment and re-registers the Discord commands.
// This is deliberate: an object that is already running keeps executing the Worker code it was
// created with (its container monitor keeps it alive), so it can't tell it is outdated. The previous
// version's object gets no more requests, but its container would keep running background jobs
// (event sync, points) against the same database. So before starting its container an object takes
// ownership through a registry object with a fixed name, which stops the previous owner's container.
function containerName(env: Env): string {
  return `api-${env.CF_VERSION_METADATA.id.slice(0, 12)}`
}
const REGISTRY_NAME = 'api-registry'
const HANDOVER_KEY = 'handover'
const HANDOVER_RETRY_MS = 60_000
const RETIRE_TIMEOUT_MS = 15_000
class RetiredError extends Error {}
// After this many failed starts in a row the Worker stops starting containers for a cooldown and
// answers 503 with the last failure reason, so a build that cannot start doesn't restart in a loop.
const MAX_CONSECUTIVE_START_FAILURES = 3
const START_FAILURE_COOLDOWN_MS = 60_000
// A container whose /build-id differs from this deploy's BUILD_ID runs an older image. The new
// image can reach Cloudflare minutes after the Worker goes live, so replace it again every
// cooldown for a window after the first mismatch, then serve it anyway so a build mismatch never
// takes the site down.
const BUILD_RESTART_COOLDOWN_MS = 5 * 60_000
const BUILD_RESTART_WINDOW_MS = 30 * 60_000
// Startup = .NET boot + full event replay into the projections; the API only listens after that.
const READY_TIMEOUT_MS = 240_000
const READY_PROBE_INTERVAL_MS = 200
const STOP_ATTEMPTS = 50
// Storage key for the Worker version that started the running container. See replaceIfOutdated.
const STARTED_BY_VERSION_KEY = 'containerStartedByVersion'

export class ApiContainer extends DurableObject<Env> {
  private starting: Promise<void> | undefined
  private monitoring: Promise<void> | undefined
  private consecutiveStartFailures = 0
  private lastStartFailure: { at: number; reason: string } | undefined
  private lastExit: string | undefined
  private verifiedBuild: string | undefined
  private ready = false
  private verifying: Promise<void> | undefined
  private firstBuildMismatch = 0
  private lastBuildRestart = 0
  private owned = false
  private nextHandoverRetry = 0
  /** Counts retirements, so a start that was under way when this object was retired gives up. */
  private retirements = 0
  private readonly handoverQueue = serialQueue()

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env)
    const container = ctx.container
    // Diagnostics for container rollover after a deploy: what this object sees when it starts.
    void ctx.storage
      .get<string>(STARTED_BY_VERSION_KEY)
      .then((startedBy) =>
        console.log(
          `ApiContainer starting: worker version ${env.CF_VERSION_METADATA.id}, container running ${container?.running}, started by version ${startedBy ?? 'none'}`,
        ),
      )
    if (container?.running) {
      // After a Durable Object restart (e.g. a deploy) the inactivity timeout is not kept.
      void ctx.blockConcurrencyWhile(() => container.setInactivityTimeout(this.idleTimeoutMs()))
      this.observeExit()
    }
  }

  /** Registry only: makes `claimant` the one object allowed to run a container. */
  claimOwnership(claimant: string): Promise<boolean> {
    return this.handoverQueue(() =>
      handOver(
        {
          load: () => this.ctx.storage.get<HandoverState>(HANDOVER_KEY),
          save: (state) => this.ctx.storage.put(HANDOVER_KEY, state),
        },
        claimant,
        async (owner) => {
          const previous = this.env.API.get(this.env.API.idFromString(owner))
          let timer: number | null = null
          try {
            await Promise.race([
              previous.retire(),
              new Promise<never>((_, reject) => {
                timer = setTimeout(() => reject(new Error('timed out')), RETIRE_TIMEOUT_MS)
              }),
            ])
          } finally {
            clearTimeout(timer)
          }
        },
      ),
    )
  }

  /**
   * Called by the registry when another version takes over. Must not wait for a start in progress:
   * that start may itself be waiting for the registry.
   */
  async retire(): Promise<void> {
    this.retirements++
    this.owned = false
    this.nextHandoverRetry = 0
    this.ready = false
    this.verifiedBuild = undefined
    const container = this.ctx.container
    if (!container?.running) return
    console.log('Another Worker version took over; stopping this API container')
    await container.destroy()
    for (let attempt = 0; container.running && attempt < STOP_ATTEMPTS; attempt++)
      await scheduler.wait(READY_PROBE_INTERVAL_MS)
    if (container.running) throw new Error('The retired API container did not stop')
  }

  private async takeOwnership(): Promise<void> {
    if (this.owned || Date.now() < this.nextHandoverRetry) return
    try {
      this.owned = await this.env.API.getByName(REGISTRY_NAME).claimOwnership(this.ctx.id.toString())
    } catch (error) {
      // Serving the site matters more than stopping the previous container at once.
      console.error('Claiming ownership of the API container failed:', error)
    }
    if (!this.owned) this.nextHandoverRetry = Date.now() + HANDOVER_RETRY_MS
  }

  private async throwIfRetired(since: number): Promise<void> {
    if (this.retirements === since) return
    this.owned = false
    this.nextHandoverRetry = 0
    const container = this.ctx.container
    if (container?.running) await container.destroy()
    throw new RetiredError('Another Worker version took over the API')
  }

  override async fetch(request: Request): Promise<Response> {
    const failure = this.lastStartFailure
    if (
      failure &&
      this.consecutiveStartFailures >= MAX_CONSECUTIVE_START_FAILURES &&
      Date.now() - failure.at < START_FAILURE_COOLDOWN_MS
    ) {
      // Don't start yet another container for a build that keeps failing.
      throw new Error(`API failed to start ${this.consecutiveStartFailures} times; last: ${failure.reason}`)
    }
    await this.startShared()
    await this.ensureCurrentBuild()

    const url = new URL(request.url)
    url.protocol = 'http:'
    url.host = 'container'
    const forwarded = new Request(url, request)
    forwarded.headers.delete('host')
    return this.ctx.container!.getTcpPort(API_PORT).fetch(forwarded)
  }

  /**
   * Replacing on a Worker version change can start the old image when the new one has not reached
   * the container app yet, and then never retries. So check what the container really runs: its
   * /build-id (the commit baked into the image) must equal this deploy's BUILD_ID.
   */
  private ensureCurrentBuild(): Promise<void> {
    const expected = this.env.BUILD_ID
    if (!expected || this.verifiedBuild === expected) return Promise.resolve()
    this.verifying ??= this.verifyBuild(expected).finally(() => {
      this.verifying = undefined
    })
    return this.verifying
  }

  private async verifyBuild(expected: string): Promise<void> {
    const container = this.ctx.container!
    const actual = await this.probeBuildId()
    if (actual === expected) {
      this.verifiedBuild = expected
      return
    }
    const now = Date.now()
    this.firstBuildMismatch ||= now
    if (
      now - this.firstBuildMismatch > BUILD_RESTART_WINDOW_MS ||
      now - this.lastBuildRestart < BUILD_RESTART_COOLDOWN_MS
    ) {
      console.error(`API container runs build ${actual}, expected ${expected}; not restarting again yet`)
      return
    }
    this.lastBuildRestart = now
    console.log(`API container runs build ${actual}, expected ${expected}; replacing it`)
    await container.destroy()
    await this.monitoring
    for (let attempt = 0; container.running && attempt < STOP_ATTEMPTS; attempt++)
      await scheduler.wait(READY_PROBE_INTERVAL_MS)
    await this.startShared()
    const after = await this.probeBuildId()
    if (after === expected) this.verifiedBuild = expected
    else console.error(`After replacing it the API container still runs build ${after}, expected ${expected}`)
  }

  private async probeBuildId(): Promise<string> {
    try {
      const response = await this.ctx.container!.getTcpPort(API_PORT).fetch('http://container/build-id', {
        headers: { 'x-forwarded-proto': 'https' },
        signal: AbortSignal.timeout(2000),
      })
      if (!response.ok) {
        await response.body?.cancel()
        return `none (HTTP ${response.status})`
      }
      return (await response.text()).trim()
    } catch (error) {
      return `unreachable (${String(error)})`
    }
  }

  /** True when a request would be answered at once: the container runs and has passed its health check. */
  isWarm(): boolean {
    return this.ready && this.ctx.container?.running === true
  }

  /** Starts the container in the background without waiting; for a request that has already been answered. */
  warm(): void {
    void this.startShared().catch((error: unknown) => console.error('Background warm-up failed:', error))
  }

  /**
   * Hands a Discord interaction that Discord has already been answered for (with a "thinking" reply)
   * to the container once it is ready, and returns at once. The API then edits that reply itself.
   */
  deferInteraction(body: string, headers: Record<string, string>): void {
    void (async () => {
      await this.startShared()
      await this.ensureCurrentBuild()
      const response = await this.ctx.container!.getTcpPort(API_PORT).fetch('http://container/discord/interactions', {
        method: 'POST',
        headers: { ...headers, 'x-deferred-interaction': '1', 'x-forwarded-proto': 'https' },
        body,
      })
      if (!response.ok) console.error(`Deferred Discord interaction answered ${response.status}`)
      await response.body?.cancel()
    })().catch((error: unknown) => console.error('Deferred Discord interaction failed:', error))
  }

  private async startShared(): Promise<void> {
    // Share one startup across concurrent requests; retry on the next request if it failed.
    this.starting ??= this.startAndWaitUntilReady()
      .then(() => {
        this.ready = true
        this.consecutiveStartFailures = 0
        this.lastStartFailure = undefined
      })
      .catch(async (error: unknown) => {
        if (error instanceof RetiredError) throw error
        this.consecutiveStartFailures++
        const reason = error instanceof Error ? error.message : String(error)
        this.lastStartFailure = { at: Date.now(), reason }
        // A container that is running but never became healthy would otherwise be probed again
        // by the next request. Destroy it so that request starts a fresh one.
        const container = this.ctx.container
        if (container?.running) {
          console.error(`Destroying the unhealthy API container: ${reason}`)
          await container.destroy().catch((destroyError: unknown) =>
            console.error('Destroying the unhealthy API container failed:', destroyError),
          )
        }
        throw error
      })
      .finally(() => {
        this.starting = undefined
      })
    await this.starting
  }

  private idleTimeoutMs(): number {
    const minutes = Number(this.env.CONTAINER_IDLE_MINUTES)
    return (Number.isFinite(minutes) && minutes > 0 ? minutes : 30) * 60 * 1000
  }

  private containerEnv(): Record<string, string> {
    const env: Record<string, string> = {
      Jwt__Key: this.env.JWT_KEY,
      ConnectionStrings__RngHelpdeskDB: this.env.DB_CONNECTION_STRING,
      // One JSON object per line, so each log entry stays a single searchable record in Cloudflare.
      Logging__Console__FormatterName: 'json',
    }
    // First-Owner bootstrap: the API requires all three keys or none, so pass them as a set.
    const { BOOTSTRAP_OWNER_DISCORD_ID, BOOTSTRAP_OWNER_USERNAME, BOOTSTRAP_OWNER_PASSWORD } =
      this.env
    if (BOOTSTRAP_OWNER_DISCORD_ID || BOOTSTRAP_OWNER_USERNAME || BOOTSTRAP_OWNER_PASSWORD) {
      env.Bootstrap__OwnerDiscordId = BOOTSTRAP_OWNER_DISCORD_ID ?? ''
      env.Bootstrap__OwnerUsername = BOOTSTRAP_OWNER_USERNAME ?? ''
      env.Bootstrap__OwnerPassword = BOOTSTRAP_OWNER_PASSWORD ?? ''
    }
    // Discord slash commands: the API disables its interactions endpoint unless all three are set.
    const { DISCORD_PUBLIC_KEY, DISCORD_APPLICATION_ID, DISCORD_BOT_TOKEN } = this.env
    if (DISCORD_PUBLIC_KEY && DISCORD_APPLICATION_ID && DISCORD_BOT_TOKEN) {
      env.Discord__PublicKey = DISCORD_PUBLIC_KEY
      env.Discord__ApplicationId = DISCORD_APPLICATION_ID
      env.Discord__BotToken = DISCORD_BOT_TOKEN
      // Optional: the admin-only channel /apply posts applications to. /apply stays off without it.
      if (this.env.DISCORD_REVIEW_CHANNEL_ID) env.Discord__ReviewChannelId = this.env.DISCORD_REVIEW_CHANNEL_ID
      // Optional: the server where clan events become Discord scheduled events (off without it).
      if (this.env.DISCORD_GUILD_ID) env.Discord__GuildId = this.env.DISCORD_GUILD_ID
      // Optional: the channel the monthly newsletter is posted to. Newsletter drafts stay off without it.
      if (this.env.DISCORD_NEWS_CHANNEL_ID) env.Discord__NewsChannelId = this.env.DISCORD_NEWS_CHANNEL_ID
    }
    // Shared secret for the monthly members export; without it that endpoint is off.
    if (this.env.EXPORT_TRIGGER_KEY) env.Export__TriggerKey = this.env.EXPORT_TRIGGER_KEY
    // Wise Old Man: all optional. The key raises the rate limit; the group pair links event competitions to the clan's group.
    if (this.env.WOM_API_KEY) env.Wom__ApiKey = this.env.WOM_API_KEY
    if (this.env.WOM_GROUP_ID && this.env.WOM_GROUP_VERIFICATION_CODE) {
      env.Wom__GroupId = this.env.WOM_GROUP_ID
      env.Wom__GroupVerificationCode = this.env.WOM_GROUP_VERIFICATION_CODE
    }
    // A PR preview sets neither JWT_KEY nor DB_CONNECTION_STRING (its image makes its own); leave
    // out what is unset instead of passing the text "undefined".
    return Object.fromEntries(Object.entries(env).filter(([, value]) => typeof value === 'string'))
  }

  private async startAndWaitUntilReady(): Promise<void> {
    const container = this.ctx.container!
    const coldStartBegan = Date.now()
    const since = this.retirements
    await this.takeOwnership()
    await this.throwIfRetired(since)
    await this.replaceIfOutdated()
    await this.throwIfRetired(since)
    if (!container.running) {
      container.start({
        image: container.images.base,
        instance: 'basic',
        // The API must reach the Postgres provider over the internet.
        enableInternet: true,
        env: this.containerEnv(),
      })
      await this.ctx.storage.put(STARTED_BY_VERSION_KEY, this.env.CF_VERSION_METADATA.id)
      console.log(`Cold start: container.start requested ${Date.now() - coldStartBegan} ms in`)
    }
    this.observeExit()
    await container.setInactivityTimeout(this.idleTimeoutMs())

    // `running` means start was requested, not that Kestrel is listening yet.
    const port = container.getTcpPort(API_PORT)
    const startedAt = Date.now()
    let lastProbe = 'no answer'
    while (Date.now() - startedAt < READY_TIMEOUT_MS) {
      await this.throwIfRetired(since)
      if (!container.running) {
        // The process exited while we waited (the monitor logs why): start it again rather than
        // probing a stopped container until the deadline.
        console.log('API container is not running; starting it again')
        container.start({
          image: container.images.base,
          instance: 'basic',
          enableInternet: true,
          env: this.containerEnv(),
        })
        await this.ctx.storage.put(STARTED_BY_VERSION_KEY, this.env.CF_VERSION_METADATA.id)
        this.observeExit()
        await scheduler.wait(1000)
      }
      try {
        const response = await port.fetch('http://container/health', {
          headers: { 'x-forwarded-proto': 'https' },
          signal: AbortSignal.timeout(1000),
        })
        await response.body?.cancel()
        if (response.ok && this.retirements === since) {
          console.log(
            `API container ready after ${Date.now() - startedAt} ms (${Date.now() - coldStartBegan} ms since this start began)`,
          )
          return
        }
        lastProbe = `health answered ${response.status}`
      } catch (error) {
        // Not listening yet; keep probing.
        lastProbe = String(error)
      }
      await scheduler.wait(READY_PROBE_INTERVAL_MS)
    }
    throw new Error(
      `API container did not become ready on port ${API_PORT} within ${READY_TIMEOUT_MS} ms (container running: ${container.running}; last exit: ${this.lastExit ?? 'none'}; last probe: ${lastProbe}). The container's own log (Cloudflare dashboard, Containers) has the startup error.`,
    )
  }

  /**
   * A deploy restarts this Durable Object with the new Worker code, but a container that is
   * already running keeps going on the image and environment it was started with. Without this,
   * it would serve the old API until it next went idle, which steady traffic can put off
   * indefinitely. So stop a container that an earlier Worker version started; the caller then
   * starts the current image. Every new Worker version counts, `wrangler secret put` included,
   * since secrets also only reach the container at start.
   */
  private async replaceIfOutdated(): Promise<void> {
    const container = this.ctx.container!
    if (!container.running) return

    const startedBy = await this.ctx.storage.get<string>(STARTED_BY_VERSION_KEY)
    const current = this.env.CF_VERSION_METADATA.id
    if (startedBy === current) return

    console.log(
      `Replacing the API container started by Worker version ${startedBy ?? 'unknown'} with one for ${current}`,
    )
    await container.destroy()
    // Let the old container's monitor settle so observeExit attaches to the new one, and make
    // sure it is really gone before the caller decides whether to start one.
    await this.monitoring
    for (let attempt = 0; container.running && attempt < STOP_ATTEMPTS; attempt++)
      await scheduler.wait(READY_PROBE_INTERVAL_MS)
    if (container.running) throw new Error('The outdated API container did not stop')
  }

  private observeExit(): void {
    if (this.monitoring) return
    this.monitoring = this.ctx
      .container!.monitor()
      .then((exit) => {
        this.lastExit = JSON.stringify(exit) ?? 'exited'
        this.ready = false
        this.verifiedBuild = undefined
        console.log(`API container exited: ${JSON.stringify(exit)}`)
      })
      .catch((error: unknown) => console.error('API container failed:', error))
      .finally(() => {
        this.monitoring = undefined
      })
    this.ctx.waitUntil(this.monitoring)
  }
}

const DISCORD_PING = 1
const DISCORD_APPLICATION_COMMAND = 2
const DISCORD_MESSAGE_COMPONENT = 3
const DISCORD_MODAL_SUBMIT = 5
const DISCORD_EPHEMERAL = 64
// Only the reply that opens a modal can't be deferred, so the Worker returns /apply's modal itself
// (the same JSON the API uses). Submitting it and the review buttons are deferred like any command.
const APPLY_COMMAND = 'apply'
const APPLY_MODAL_ID = 'apply:modal'
const APPLY_BUTTON_PREFIX = 'apply:'
// /request-points review buttons open a modal, which can't be deferred, so a cold container can only ask to press again.
// The modal's submit is deferred like any other interaction.
const POINTS_PREFIX = 'points:'

function hexToBytes(hex: string): Uint8Array<ArrayBuffer> {
  const bytes = new Uint8Array(new ArrayBuffer(hex.length / 2))
  for (let i = 0; i < bytes.length; i++) bytes[i] = parseInt(hex.slice(i * 2, i * 2 + 2), 16)
  return bytes
}

async function validDiscordSignature(request: Request, body: string, publicKeyHex: string): Promise<boolean> {
  const signature = request.headers.get('x-signature-ed25519')
  const timestamp = request.headers.get('x-signature-timestamp')
  if (!signature || !timestamp || !/^[0-9a-fA-F]{128}$/.test(signature) || !/^[0-9a-fA-F]{64}$/.test(publicKeyHex.trim()))
    return false
  const key = await crypto.subtle.importKey('raw', hexToBytes(publicKeyHex.trim()), { name: 'Ed25519' }, false, ['verify'])
  return crypto.subtle.verify('Ed25519', key, hexToBytes(signature), new TextEncoder().encode(timestamp + body))
}

function json(value: unknown): Response {
  return new Response(JSON.stringify(value), { headers: { 'content-type': 'application/json' } })
}

/**
 * Discord gives a slash command 3 seconds, and a cold container takes longer. So this checks Discord's
 * signature itself and, when the container is not warm, answers at once ("thinking") and lets the
 * container finish the job and edit the reply. A warm container is called directly, as before.
 * Returns undefined to fall through to the plain forward (not configured, or not a call it can judge).
 */
async function handleDiscordInteraction(request: Request, env: Env, ctx: ExecutionContext): Promise<Response | undefined> {
  const publicKey: string = env.DISCORD_PUBLIC_KEY ?? ''
  if (!publicKey) return undefined

  const body = await request.clone().text()
  if (!(await validDiscordSignature(request, body, publicKey)))
    return new Response('invalid request signature', { status: 401 })

  let interaction: { type?: number; data?: { name?: string; custom_id?: string } }
  try {
    interaction = JSON.parse(body)
  } catch {
    return undefined
  }
  if (interaction.type === DISCORD_PING) return json({ type: 1 })

  const stub = env.API.getByName(containerName(env))
  if (await stub.isWarm()) return undefined

  const customId = interaction.data?.custom_id ?? ''
  const isApplyCommand = interaction.type === DISCORD_APPLICATION_COMMAND && interaction.data?.name === APPLY_COMMAND
  const isApplySubmit = interaction.type === DISCORD_MODAL_SUBMIT && customId === APPLY_MODAL_ID
  const isReviewButton = interaction.type === DISCORD_MESSAGE_COMPONENT && customId.startsWith(APPLY_BUTTON_PREFIX)

  // The modal opens at once; the container's checks (already a member, already pending) run on submit.
  if (isApplyCommand) {
    ctx.waitUntil(Promise.resolve(stub.warm()))
    return json(applyModal)
  }

  if (interaction.type === DISCORD_MESSAGE_COMPONENT && customId.startsWith(POINTS_PREFIX)) {
    ctx.waitUntil(Promise.resolve(stub.warm()))
    return json({
      type: 4,
      data: { content: 'The site was asleep and is starting now. Press the button again in a few seconds.', flags: DISCORD_EPHEMERAL },
    })
  }

  const isPointsSubmit = interaction.type === DISCORD_MODAL_SUBMIT && customId.startsWith(POINTS_PREFIX)
  const deferredReply = isReviewButton || isPointsSubmit
    ? { type: 6 } // deferred update: the review message stays as it is until the container edits it
    : interaction.type === DISCORD_APPLICATION_COMMAND || isApplySubmit
      ? { type: 5, data: { flags: DISCORD_EPHEMERAL } }
      : undefined
  if (deferredReply) {
    const headers: Record<string, string> = {
      'content-type': 'application/json',
      'x-signature-ed25519': request.headers.get('x-signature-ed25519') ?? '',
      'x-signature-timestamp': request.headers.get('x-signature-timestamp') ?? '',
    }
    ctx.waitUntil(Promise.resolve(stub.deferInteraction(body, headers)))
    return json(deferredReply)
  }

  return undefined
}

export default {
  async fetch(request, env, ctx): Promise<Response> {
    const url = new URL(request.url)

    if (request.method === 'POST' && url.pathname === '/api/discord/interactions') {
      try {
        const answered = await handleDiscordInteraction(request, env, ctx)
        if (answered) return answered
      } catch (error) {
        // Fall back to the plain forward: the API checks the signature again.
        console.error('Discord interaction pre-check failed:', error)
      }
    }

    if (url.pathname === '/api' || url.pathname.startsWith('/api/')) {
      const limited = await enforceApiRateLimit(request, env)
      if (limited) return limited

      url.pathname = url.pathname.slice('/api'.length) || '/'
      const forwarded = new Request(url, request)
      // TLS ends here; tell the API the original scheme and client so it doesn't redirect.
      forwarded.headers.set('x-forwarded-proto', 'https')
      const clientIp = request.headers.get('cf-connecting-ip')
      if (clientIp) forwarded.headers.set('x-forwarded-for', clientIp)

      try {
        return await env.API.getByName(containerName(env)).fetch(forwarded)
      } catch (error) {
        console.error('API request failed:', error)
        // Say why, in a short form for anonymous callers: the reason is built from exit codes and
        // probe results only, never from configuration or the container's output.
        const reason = error instanceof Error ? error.message.slice(0, 300) : 'unknown error'
        return new Response(`The API is unavailable. Try again in a moment.\n\nReason: ${reason}`, {
          status: 503,
        })
      }
    }

    return env.ASSETS.fetch(request)
  },

  // Wakes a sleeping container on the 1st-3rd so the API's monthly members export (which runs at
  // startup and hourly) can send. The request only needs to start it; the result is not used.
  async scheduled(_controller, env, ctx): Promise<void> {
    ctx.waitUntil(
      env.API.getByName(containerName(env))
        .fetch(new Request('https://api/health'))
        .then((response) => console.log(`Monthly wake-up: /health answered ${response.status}.`))
        .catch((error) => console.error('Monthly wake-up failed:', error)),
    )
  },
} satisfies ExportedHandler<Env>
