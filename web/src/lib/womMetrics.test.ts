import { describe, expect, it } from 'vitest'
import { bosses, normalizeMetric, skills } from './womMetrics'

describe('WOM metric lists', () => {
  it('has the 23 skills', () => expect(skills).toHaveLength(23))

  it.each([
    ['skills', skills],
    ['bosses', bosses],
  ])('every %s name normalizes to a unique, non-empty id', (_n, list) => {
    const ids = list.map(normalizeMetric)
    expect(ids.every(Boolean)).toBe(true)
    expect(new Set(ids).size).toBe(list.length)
  })

  it('matches the server normalizer', () => {
    expect(normalizeMetric("Kree'Arra")).toBe('kreearra')
    expect(normalizeMetric('Tombs of Amascut: Expert Mode')).toBe('tombs_of_amascut_expert_mode')
  })
})
