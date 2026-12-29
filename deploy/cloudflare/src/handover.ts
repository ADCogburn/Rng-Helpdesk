// Keeps one API container running across Worker versions. Each version has its own Durable Object,
// so a registry object with a fixed name remembers which one owns the API and stops the others.

export interface HandoverState {
  owner?: string
  /** Former owners whose container has not been confirmed stopped. */
  stale: string[]
}

export interface HandoverStore {
  load(): Promise<HandoverState | undefined>
  save(state: HandoverState): Promise<void>
}

/**
 * Makes `claimant` the owner and stops every other owner's container. The claimant that asked last
 * wins, so a rollback to an earlier version works too. Returns false when a former owner could not
 * be stopped; it stays recorded and the next claim tries again.
 */
export async function handOver(
  store: HandoverStore,
  claimant: string,
  retire: (owner: string) => Promise<void>,
): Promise<boolean> {
  const state = (await store.load()) ?? { stale: [] }
  const others = new Set(state.stale)
  if (state.owner) others.add(state.owner)
  others.delete(claimant)
  if (state.owner === claimant && others.size === 0) return true

  // Recorded before anything is stopped, so an interrupted handover is finished by the next claim.
  await store.save({ owner: claimant, stale: [...others] })
  if (others.size === 0) return true

  const stale: string[] = []
  for (const other of others) {
    try {
      await retire(other)
    } catch (error) {
      console.error(`Stopping the previous API container ${other} failed:`, error)
      stale.push(other)
    }
  }
  await store.save({ owner: claimant, stale })
  return stale.length === 0
}

/** Runs tasks one after another; a failed task doesn't stop the ones behind it. */
export function serialQueue() {
  let tail: Promise<unknown> = Promise.resolve()
  return <T>(task: () => Promise<T>): Promise<T> => {
    const run = tail.then(task)
    tail = run.catch(() => undefined)
    return run
  }
}
