import assert from 'node:assert/strict'
import { test } from 'node:test'
import { fileURLToPath } from 'node:url'
import { build } from 'esbuild'

const bundle = await build({
  entryPoints: [fileURLToPath(new URL('../src/rateLimit.ts', import.meta.url))],
  bundle: true,
  write: false,
  format: 'esm',
})
const { enforceApiRateLimit, clientIp, isApiPath, isDiscordInteractions } = await import(
  'data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64')
)
console.error = () => {}

function limiter(allow) {
  const calls = []
  return {
    calls,
    async limit({ key }) {
      calls.push(key)
      return { success: allow }
    },
  }
}

function request(path, { method = 'GET', ip = '203.0.113.9' } = {}) {
  return new Request(`https://rnghelpdesk.com${path}`, {
    method,
    headers: ip ? { 'cf-connecting-ip': ip } : {},
  })
}

test('static asset paths are not rate limited', async () => {
  const api = limiter(false)
  const result = await enforceApiRateLimit(request('/login'), { API_RATE_LIMITER: api })
  assert.equal(result, undefined)
  assert.deepEqual(api.calls, [])
})

test('an API request under the limit is allowed and keyed by client IP', async () => {
  const api = limiter(true)
  const result = await enforceApiRateLimit(request('/api/public/overview'), { API_RATE_LIMITER: api })
  assert.equal(result, undefined)
  assert.deepEqual(api.calls, ['203.0.113.9'])
})

test('an API request over the limit is 429 with Retry-After', async () => {
  const result = await enforceApiRateLimit(request('/api/public/overview'), {
    API_RATE_LIMITER: limiter(false),
  })
  assert.equal(result.status, 429)
  assert.equal(result.headers.get('retry-after'), '60')
  assert.match(await result.text(), /Too many requests/)
})

test('login is checked against the login limiter first', async () => {
  const login = limiter(false)
  const api = limiter(true)
  const result = await enforceApiRateLimit(request('/api/auth/login', { method: 'POST' }), {
    LOGIN_RATE_LIMITER: login,
    API_RATE_LIMITER: api,
  })
  assert.equal(result.status, 429)
  assert.deepEqual(login.calls, ['203.0.113.9'])
  assert.deepEqual(api.calls, [])
})

test('a successful login still consumes the general API allowance', async () => {
  const login = limiter(true)
  const api = limiter(true)
  const result = await enforceApiRateLimit(request('/api/auth/login', { method: 'POST' }), {
    LOGIN_RATE_LIMITER: login,
    API_RATE_LIMITER: api,
  })
  assert.equal(result, undefined)
  assert.deepEqual(login.calls, ['203.0.113.9'])
  assert.deepEqual(api.calls, ['203.0.113.9'])
})

test('Discord interactions skip the IP limiters', async () => {
  const api = limiter(false)
  const result = await enforceApiRateLimit(request('/api/discord/interactions', { method: 'POST' }), {
    API_RATE_LIMITER: api,
  })
  assert.equal(result, undefined)
  assert.deepEqual(api.calls, [])
})

test('a missing client IP shares the unknown bucket', async () => {
  const api = limiter(true)
  await enforceApiRateLimit(request('/api/health', { ip: '' }), { API_RATE_LIMITER: api })
  assert.deepEqual(api.calls, ['unknown'])
})

test('missing bindings skip the check', async () => {
  const result = await enforceApiRateLimit(request('/api/public/overview'), {})
  assert.equal(result, undefined)
})

test('a limiter error allows the request', async () => {
  const result = await enforceApiRateLimit(request('/api/public/overview'), {
    API_RATE_LIMITER: {
      async limit() {
        throw new Error('unavailable')
      },
    },
  })
  assert.equal(result, undefined)
})

test('path helpers', () => {
  assert.equal(isApiPath('/api'), true)
  assert.equal(isApiPath('/api/auth/login'), true)
  assert.equal(isApiPath('/login'), false)
  assert.equal(isDiscordInteractions('/api/discord/interactions'), true)
  assert.equal(clientIp(request('/api', { ip: '  198.51.100.2  ' })), '198.51.100.2')
})
