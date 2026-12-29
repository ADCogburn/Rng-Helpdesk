// Edge rate limits for /api. Checked in the Worker before the request reaches the Durable
// Object, so a flood never wakes or overloads the single API container. Discord interactions
// are left out: the Worker already rejects a bad signature, and Discord's own IPs would share
// one bucket. Limits are per client IP (CF-Connecting-IP). Cloudflare's binding counts per
// location and is approximate; that is enough to blunt credential stuffing and API floods.
// Volumetric DDoS is absorbed by Cloudflare's network in front of the custom domain.

export type RateLimiter = {
  limit: (options: { key: string }) => Promise<{ success: boolean }>
}

export type RateLimitEnv = {
  API_RATE_LIMITER?: RateLimiter
  LOGIN_RATE_LIMITER?: RateLimiter
}

const API_PREFIX = '/api'
const LOGIN_PATH = '/api/auth/login'
const DISCORD_PATH = '/api/discord/interactions'
const RETRY_AFTER_SECONDS = '60'

export function clientIp(request: Request): string {
  return request.headers.get('cf-connecting-ip')?.trim() || 'unknown'
}

export function isApiPath(pathname: string): boolean {
  return pathname === API_PREFIX || pathname.startsWith(`${API_PREFIX}/`)
}

export function isDiscordInteractions(pathname: string): boolean {
  return pathname === DISCORD_PATH
}

export function tooManyRequests(): Response {
  return new Response('Too many requests. Try again in a minute.', {
    status: 429,
    headers: {
      'retry-after': RETRY_AFTER_SECONDS,
      'content-type': 'text/plain; charset=utf-8',
    },
  })
}

/**
 * Returns a 429 when this /api request is over its limit, otherwise undefined so the caller
 * can forward it. Missing bindings (local tests) skip the check. A limiter error is logged
 * and the request is allowed, so a Cloudflare rate-limit outage does not take the site down.
 */
export async function enforceApiRateLimit(
  request: Request,
  env: RateLimitEnv,
): Promise<Response | undefined> {
  const url = new URL(request.url)
  if (!isApiPath(url.pathname) || isDiscordInteractions(url.pathname)) return undefined

  const ip = clientIp(request)

  try {
    if (request.method === 'POST' && url.pathname === LOGIN_PATH && env.LOGIN_RATE_LIMITER) {
      const { success } = await env.LOGIN_RATE_LIMITER.limit({ key: ip })
      if (!success) return tooManyRequests()
    }

    if (env.API_RATE_LIMITER) {
      const { success } = await env.API_RATE_LIMITER.limit({ key: ip })
      if (!success) return tooManyRequests()
    }
  } catch (error) {
    console.error('API rate limit check failed:', error)
  }

  return undefined
}
