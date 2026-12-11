// After a deploy the old hashed chunks are gone, so a tab opened before it fails the first time it
// lazy-loads a route it hasn't visited yet. A full reload fetches the new index.html and its chunks.

const reloadKey = 'rng-stale-chunk-reload'
/** A reload this recent that still failed means the chunk is really missing; don't loop. */
const retryWindowMs = 10_000

/** Indirection so tests can spy on it: jsdom's `location.reload` can't be replaced. */
export const page = { reload: () => window.location.reload() }

/** The messages Chrome, Firefox and Safari give when a dynamic import or its CSS fails to load. */
export function isChunkLoadError(error: unknown): boolean {
  const message = error instanceof Error ? error.message : String(error)
  return /dynamically imported module|importing a module script failed|unable to preload css/i.test(
    message,
  )
}

/** Whether a reload is worth trying, i.e. one wasn't just tried. Has no side effects. */
export function canReloadForStaleChunk(now = Date.now()): boolean {
  return now - Number(sessionStorage.getItem(reloadKey) ?? 0) >= retryWindowMs
}

/** Reloads the page unless that was already tried moments ago. Returns whether it reloads. */
export function reloadForStaleChunk(now = Date.now()): boolean {
  if (!canReloadForStaleChunk(now)) return false
  sessionStorage.setItem(reloadKey, String(now))
  page.reload()
  return true
}
