// Runs the real ApiContainer against in-memory stand-ins for Durable Objects and containers.
import assert from 'node:assert/strict'
import { beforeEach, test } from 'node:test'
import { fileURLToPath } from 'node:url'
import { build } from 'esbuild'

const bundle = await build({
  entryPoints: [fileURLToPath(new URL('../src/index.ts', import.meta.url))],
  bundle: true,
  write: false,
  format: 'esm',
  plugins: [
    {
      name: 'cloudflare-stub',
      setup(b) {
        b.onResolve({ filter: /^cloudflare:workers$/ }, () => ({ path: 'cf', namespace: 'cf' }))
        b.onLoad({ filter: /.*/, namespace: 'cf' }, () => ({
          contents: 'export class DurableObject { constructor(ctx, env) { this.ctx = ctx; this.env = env } }',
        }))
      },
    },
  ],
})
globalThis.scheduler = { wait: (ms) => new Promise((r) => setTimeout(r, Math.min(ms, 1))) }
console.log = () => {}
console.error = () => {}
const { ApiContainer } = await import(
  'data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64')
)

let objects, failRetire, healthy

function makeContainer() {
  let exit
  return {
    running: false,
    starts: 0,
    images: { base: 'image' },
    start() {
      this.running = true
      this.starts++
    },
    monitor: () => new Promise((r) => (exit = r)),
    async destroy() {
      this.running = false
      exit?.()
    },
    async setInactivityTimeout() {},
    getTcpPort: () => ({ fetch: async () => new Response('ok', { status: healthy ? 200 : 503 }) }),
  }
}

function object(name, version) {
  if (!objects.has(name)) {
    const data = new Map()
    const ctx = {
      id: { toString: () => name },
      container: makeContainer(),
      storage: { get: async (k) => data.get(k), put: async (k, v) => void data.set(k, structuredClone(v)) },
      blockConcurrencyWhile: (f) => f(),
      waitUntil() {},
    }
    const env = {
      CF_VERSION_METADATA: { id: version },
      CONTAINER_IDLE_MINUTES: '30',
      BUILD_ID: '',
      API: {
        getByName: (n) => object(n, version).stub,
        idFromString: (id) => id,
        get: (id) => ({
          retire: async () => {
            if (failRetire) throw new Error('unreachable')
            await objects.get(id).stub.retire()
          },
        }),
      },
    }
    objects.set(name, { ctx, stub: new ApiContainer(ctx, env) })
  }
  return objects.get(name)
}

const call = (o) => o.stub.fetch(new Request('https://site/health'))
const running = () => [...objects].filter(([, o]) => o.ctx.container.running).map(([n]) => n)

beforeEach(() => {
  objects = new Map()
  failRetire = false
  healthy = true
})

test('a new version stops the previous container', async () => {
  await call(object('v1', '1'))
  await call(object('v1', '1'))
  assert.deepEqual(running(), ['v1'])
  await call(object('v2', '2'))
  assert.deepEqual(running(), ['v2'])
})

test('rolling back hands ownership back', async () => {
  await call(object('v1', '1'))
  await call(object('v2', '2'))
  await call(object('v1', '1'))
  assert.deepEqual(running(), ['v1'])
})

test('a container retired while starting is not restarted', async () => {
  healthy = false
  const v1 = object('v1', '1')
  const pending = assert.rejects(call(v1), /took over/)
  while (!v1.ctx.container.running) await scheduler.wait(1)
  healthy = true
  await call(object('v2', '2'))
  await pending
  assert.deepEqual(running(), ['v2'])
  assert.equal(v1.ctx.container.starts, 1)
})

test('concurrent claims leave one container', async () => {
  await Promise.allSettled([call(object('v1', '1')), call(object('v2', '2'))])
  assert.equal(running().length, 1)
})

test('a failed stop does not block the new version and is retried', async (t) => {
  await call(object('v1', '1'))
  failRetire = true
  const v2 = object('v2', '2')
  await call(v2)
  assert.deepEqual(running(), ['v1', 'v2'])
  failRetire = false
  const later = Date.now() + 61_000
  t.mock.method(Date, 'now', () => later)
  await call(v2)
  assert.deepEqual(running(), ['v2'])
})
