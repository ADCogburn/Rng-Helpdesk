import { STAFF_RANKS, type AdminRankThreshold, type Rank } from '@/api/types'
import { formatNumber } from '@/lib/format'
import { isPointRank, rankKey, rankLabel } from '@/lib/ranks'

/** A non-negative whole number, or null when the draft is not one. */
export function parseThresholdDraft(draft: string): number | null {
  const text = draft.trim()
  if (!/^\d+$/.test(text)) return null
  const value = Number(text)
  return Number.isSafeInteger(value) ? value : null
}

/**
 * Mirrors the server's rules for point ranks: no two share a threshold, and the lowest stays at 0.
 * Staff-rank thresholds are only a promotion guide, so any whole number is fine.
 */
export function validateThreshold(
  draft: string,
  rank: Rank,
  thresholds: readonly AdminRankThreshold[],
): string | null {
  const value = parseThresholdDraft(draft)
  if (value === null) return 'Enter a whole number, 0 or more.'
  if (!isPointRank(rank)) return null

  const others = thresholds.filter((t) => isPointRank(t.rank) && rankKey(t.rank) !== rankKey(rank))
  const taken = others.find((t) => t.pointsRequired === value)
  if (taken) return `${rankLabel(taken.rank)} already needs ${formatNumber(value)}.`

  const isLowest = others.every(
    (t) =>
      t.pointsRequired >
      (thresholds.find((s) => rankKey(s.rank) === rankKey(rank))?.pointsRequired ?? 0),
  )
  if (isLowest && value !== 0) return `${rankLabel(rank)} is the lowest rank and must stay at 0.`
  return null
}

/** Whether a draft is a different, valid value that can be saved. */
export function canSaveThreshold(
  draft: string,
  saved: number | undefined,
  rank: Rank,
  thresholds: readonly AdminRankThreshold[],
): boolean {
  const value = parseThresholdDraft(draft)
  return value !== null && value !== saved && validateThreshold(draft, rank, thresholds) === null
}

export const MAX_RANK_NAME_LENGTH = 50

/** The point rank with the lowest threshold: it cannot be deleted. */
export function lowestPointRank(thresholds: readonly AdminRankThreshold[]): Rank | null {
  const points = thresholds.filter((t) => isPointRank(t.rank))
  if (points.length === 0) return null
  return points.reduce((low, t) => (t.pointsRequired < low.pointsRequired ? t : low)).rank
}

/** The point rank a deleted rank's members fall to: the next lower threshold. */
export function nextLowerPointRank(
  thresholds: readonly AdminRankThreshold[],
  rank: Rank,
): Rank | null {
  const saved = thresholds.find((t) => rankKey(t.rank) === rankKey(rank))
  if (!saved) return null
  const lower = thresholds.filter(
    (t) => isPointRank(t.rank) && t.pointsRequired < saved.pointsRequired,
  )
  if (lower.length === 0) return null
  return lower.reduce((high, t) => (t.pointsRequired > high.pointsRequired ? t : high)).rank
}

/** Mirrors the server's name rules: required, at most 50 characters, unique ignoring case, never a staff rank name. */
export function validateRankName(
  draft: string,
  thresholds: readonly AdminRankThreshold[],
  ownRank?: Rank,
): string | null {
  const name = draft.trim()
  if (!name) return 'Enter a name.'
  if (name.length > MAX_RANK_NAME_LENGTH) return `Use ${MAX_RANK_NAME_LENGTH} characters or fewer.`
  const squash = (text: string) => text.toLowerCase().replace(/\s+/g, '')
  const staff = STAFF_RANKS.find((n) => squash(n) === squash(name))
  if (staff) return `${rankLabel({ id: null, name: staff })} is a staff rank name.`
  const clash = thresholds.find(
    (t) =>
      isPointRank(t.rank) &&
      (!ownRank || rankKey(t.rank) !== rankKey(ownRank)) &&
      t.rank.name.toLowerCase() === name.toLowerCase(),
  )
  if (clash) return `${rankLabel(clash.rank)} is already a rank name.`
  return null
}
