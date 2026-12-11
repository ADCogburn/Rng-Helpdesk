// Cloudflare Worker for RngHelpdesk. Two jobs:
//  1. Serve the built web app (web/dist) as static assets with SPA fallback. wrangler.jsonc routes
//     everything except /api/* straight to the assets, so the Worker only sees API traffic.
//  2. Forward /api/* to the RngHelpdesk.Api container with the /api prefix stripped, the same
//     rewrite the Vite dev proxy does (web/vite.config.ts).
//
// The API keeps its read models in memory, so exactly one container may run: every request goes
// to the single Durable Object named "api", which owns the one container.

import { DurableObject } from 'cloudflare:workers'

const API_PORT = 8080
const CONTAINER_NAME = 'api'
// Startup = .NET boot + full event replay into the projections; the API only listens after that.
const READY_ATTEMPTS = 300
const READY_PROBE_INTERVAL_MS = 200

export class ApiContainer extends DurableObject<Env> {
  private starting: Promise<void> | undefined
  private monitoring: Promise<void> | undefined

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env)
    const container = ctx.container
    if (container?.running) {
      // After a Durable Object restart (e.g. a deploy) the inactivity timeout is not kept.
      void ctx.blockConcurrencyWhile(() => container.setInactivityTimeout(this.idleTimeoutMs()))
      this.observeExit()
    }
  }

  override async fetch(request: Request): Promise<Response> {
    // Share one startup across concurrent requests; retry on the next request if it failed.
    this.starting ??= this.startAndWaitUntilReady().finally(() => {
      this.starting = undefined
    })
    await this.starting

    const url = new URL(request.url)
    url.protocol = 'http:'
    url.host = 'container'
    const forwarded = new Request(url, request)
    forwarded.headers.delete('host')
    return this.ctx.container!.getTcpPort(API_PORT).fetch(forwarded)
  }

  private idleTimeoutMs(): number {
    const minutes = Number(this.env.CONTAINER_IDLE_MINUTES)
    return (Number.isFinite(minutes) && minutes > 0 ? minutes : 30) * 60 * 1000
  }

  private containerEnv(): Record<string, string> {
    const env: Record<string, string> = {
      Jwt__Key: this.env.JWT_KEY,
      ConnectionStrings__RngHelpdeskDB: this.env.DB_CONNECTION_STRING,
    }
    // First-Owner bootstrap: the API requires all three keys or none, so pass them as a set.
    const { BOOTSTRAP_OWNER_DISCORD_ID, BOOTSTRAP_OWNER_USERNAME, BOOTSTRAP_OWNER_PASSWORD } =
      this.env
    if (BOOTSTRAP_OWNER_DISCORD_ID || BOOTSTRAP_OWNER_USERNAME || BOOTSTRAP_OWNER_PASSWORD) {
      env.Bootstrap__OwnerDiscordId = BOOTSTRAP_OWNER_DISCORD_ID ?? ''
      env.Bootstrap__OwnerUsername = BOOTSTRAP_OWNER_USERNAME ?? ''
      env.Bootstrap__OwnerPassword = BOOTSTRAP_OWNER_PASSWORD ?? ''
    }
    return env
  }

  private async startAndWaitUntilReady(): Promise<void> {
    const container = this.ctx.container!
    if (!container.running) {
      container.start({
        image: container.images.base,
        instance: 'basic',
        // The API must reach the Postgres provider over the internet.
        enableInternet: true,
        env: this.containerEnv(),
      })
    }
    this.observeExit()
    await container.setInactivityTimeout(this.idleTimeoutMs())

    // `running` means start was requested, not that Kestrel is listening yet.
    const port = container.getTcpPort(API_PORT)
    for (let attempt = 0; attempt < READY_ATTEMPTS; attempt++) {
      try {
        const response = await port.fetch('http://container/health', {
          headers: { 'x-forwarded-proto': 'https' },
          signal: AbortSignal.timeout(1000),
        })
        await response.body?.cancel()
        if (response.ok) return
      } catch {
        // Not listening yet; keep probing.
      }
      await scheduler.wait(READY_PROBE_INTERVAL_MS)
    }
    throw new Error(`API container did not become ready on port ${API_PORT}`)
  }

  private observeExit(): void {
    if (this.monitoring) return
    this.monitoring = this.ctx
      .container!.monitor()
      .then(() => console.log('API container exited'))
      .catch((error: unknown) => console.error('API container failed:', error))
      .finally(() => {
        this.monitoring = undefined
      })
    this.ctx.waitUntil(this.monitoring)
  }
}

export default {
  async fetch(request, env): Promise<Response> {
    const url = new URL(request.url)

    if (url.pathname === '/api' || url.pathname.startsWith('/api/')) {
      url.pathname = url.pathname.slice('/api'.length) || '/'
      const forwarded = new Request(url, request)
      // TLS ends here; tell the API the original scheme and client so it doesn't redirect.
      forwarded.headers.set('x-forwarded-proto', 'https')
      const clientIp = request.headers.get('cf-connecting-ip')
      if (clientIp) forwarded.headers.set('x-forwarded-for', clientIp)

      try {
        return await env.API.getByName(CONTAINER_NAME).fetch(forwarded)
      } catch (error) {
        console.error('API request failed:', error)
        return new Response('The API is unavailable. Try again in a moment.', { status: 503 })
      }
    }

    return env.ASSETS.fetch(request)
  },
} satisfies ExportedHandler<Env>
