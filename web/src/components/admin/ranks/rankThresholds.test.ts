import { describe, expect, it } from 'vitest'
import type { AdminRankThreshold, Rank } from '@/api/types'
import {
  canSaveThreshold,
  lowestPointRank,
  nextLowerPointRank,
  parseThresholdDraft,
  validateRankName,
  validateThreshold,
} from './rankThresholds'

const point = (id: number, name: string): Rank => ({ id, name })
const staff = (name: string): Rank => ({ id: null, name })

const bronze = point(1, 'Bronze')
const iron = point(2, 'Iron')
const steel = point(3, 'Steel')
const diamond = point(11, 'Diamond')
const administrator = staff('Administrator')

const thresholds: AdminRankThreshold[] = [
  { rank: bronze, pointsRequired: 0 },
  { rank: iron, pointsRequired: 100 },
  { rank: steel, pointsRequired: 250 },
  { rank: diamond, pointsRequired: 75000 },
  { rank: administrator, pointsRequired: 9000 },
]

describe('parseThresholdDraft', () => {
  it('accepts non-negative whole numbers, ignoring surrounding spaces', () => {
    expect(parseThresholdDraft('0')).toBe(0)
    expect(parseThresholdDraft(' 1500 ')).toBe(1500)
  })

  it('rejects blanks, negatives, decimals and non-numeric text', () => {
    for (const draft of ['', '  ', '-1', '1.5', '1e3', 'abc', '12px'])
      expect(parseThresholdDraft(draft)).toBeNull()
  })

  it('rejects numbers beyond the safe integer range', () => {
    expect(parseThresholdDraft('9007199254740993')).toBeNull()
  })
})

describe('validateThreshold', () => {
  it('requires a whole number', () => {
    expect(validateThreshold('', steel, thresholds)).toBe('Enter a whole number, 0 or more.')
    expect(validateThreshold('-5', steel, thresholds)).toBe('Enter a whole number, 0 or more.')
  })

  it('lets a point rank move anywhere on the ladder, past its neighbours', () => {
    expect(validateThreshold('50', steel, thresholds)).toBeNull()
    expect(validateThreshold('80000', steel, thresholds)).toBeNull()
  })

  it('rejects a value another point rank already needs', () => {
    expect(validateThreshold('100', steel, thresholds)).toBe('Iron already needs 100.')
    expect(validateThreshold('75000', steel, thresholds)).toBe('Diamond already needs 75,000.')
  })

  it('keeps the lowest point rank at 0 and leaves 0 taken for everyone else', () => {
    expect(validateThreshold('5', bronze, thresholds)).toBe(
      'Bronze is the lowest rank and must stay at 0.',
    )
    expect(validateThreshold('0', bronze, thresholds)).toBeNull()
    expect(validateThreshold('0', steel, thresholds)).toBe('Bronze already needs 0.')
  })

  it('treats staff thresholds as guides: any whole number, even one a point rank has', () => {
    expect(validateThreshold('100', administrator, thresholds)).toBeNull()
    expect(validateThreshold('1', administrator, thresholds)).toBeNull()
  })
})

describe('canSaveThreshold', () => {
  it('allows a changed, valid value', () => {
    expect(canSaveThreshold('300', 250, steel, thresholds)).toBe(true)
  })

  it('does not allow an unchanged value', () => {
    expect(canSaveThreshold('250', 250, steel, thresholds)).toBe(false)
    expect(canSaveThreshold(' 250 ', 250, steel, thresholds)).toBe(false)
  })

  it('does not allow an invalid value', () => {
    expect(canSaveThreshold('', 250, steel, thresholds)).toBe(false)
    expect(canSaveThreshold('100', 250, steel, thresholds)).toBe(false)
  })
})

describe('lowestPointRank / nextLowerPointRank', () => {
  it('finds the lowest point rank, ignoring staff ranks', () => {
    expect(lowestPointRank(thresholds)).toEqual(bronze)
  })
  it('finds the next lower point rank', () => {
    expect(nextLowerPointRank(thresholds, steel)).toEqual(iron)
    expect(nextLowerPointRank(thresholds, bronze)).toBeNull()
  })
})

describe('validateRankName', () => {
  it('requires a name of at most 50 characters', () => {
    expect(validateRankName('  ', thresholds)).not.toBeNull()
    expect(validateRankName('x'.repeat(51), thresholds)).not.toBeNull()
    expect(validateRankName('Platinum', thresholds)).toBeNull()
  })
  it('rejects duplicates ignoring case, but allows keeping a rank own name', () => {
    expect(validateRankName('iron', thresholds)).not.toBeNull()
    expect(validateRankName('iron', thresholds, iron)).toBeNull()
  })
  it('rejects staff rank names', () => {
    expect(validateRankName('Deputy Owner', thresholds)).not.toBeNull()
    expect(validateRankName('owner', thresholds)).not.toBeNull()
  })
})
