import { describe, expect, it } from 'vitest'
import type { Rank, RankThreshold } from '@/api/types'
import { rankProgress } from './rankProgress'

const bronze: Rank = { id: 1, name: 'Bronze' }
const iron: Rank = { id: 2, name: 'Iron' }
const steel: Rank = { id: 3, name: 'Steel' }
const dragonstone: Rank = { id: 12, name: 'Dragonstone' }
const staff = (name: string): Rank => ({ id: null, name })

const thresholds: RankThreshold[] = [
  { rank: bronze, pointsRequired: 0 },
  { rank: iron, pointsRequired: 100 },
  { rank: steel, pointsRequired: 300 },
  { rank: dragonstone, pointsRequired: 1000 },
]

describe('rankProgress', () => {
  it('starts at 0% when the user has just reached their rank', () => {
    expect(rankProgress(100, iron, thresholds)).toEqual({
      status: 'next',
      nextRank: steel,
      fraction: 0,
      pointsToNext: 200,
    })
  })

  it('reports the fraction of the band and the points still needed', () => {
    expect(rankProgress(200, iron, thresholds)).toEqual({
      status: 'next',
      nextRank: steel,
      fraction: 0.5,
      pointsToNext: 100,
    })
  })

  it('reports the next rank from the lowest tier', () => {
    const result = rankProgress(25, bronze, thresholds)
    expect(result).toEqual({ status: 'next', nextRank: iron, fraction: 0.25, pointsToNext: 75 })
  })

  it('treats the top point-based rank as max', () => {
    expect(rankProgress(5000, dragonstone, thresholds)).toEqual({ status: 'max' })
  })

  it('treats admin-tier ranks as role-based, not points-based', () => {
    expect(rankProgress(5000, staff('Owner'), thresholds)).toEqual({ status: 'role' })
    expect(rankProgress(0, staff('Administrator'), thresholds)).toEqual({ status: 'role' })
    expect(rankProgress(0, staff('DeputyOwner'), thresholds)).toEqual({ status: 'role' })
  })

  it('keeps following a rank after it is renamed', () => {
    expect(rankProgress(100, { id: 2, name: 'Tin' }, thresholds)).toMatchObject({
      status: 'next',
      nextRank: steel,
    })
  })

  it('reports unknown when the rank has no threshold', () => {
    expect(rankProgress(50, { id: 11, name: 'Diamond' }, thresholds)).toEqual({ status: 'unknown' })
  })

  it('clamps progress when points sit below the threshold', () => {
    expect(rankProgress(90, iron, thresholds)).toEqual({
      status: 'next',
      nextRank: steel,
      fraction: 0,
      pointsToNext: 210,
    })
  })
})
