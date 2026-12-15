import type { AdminRankThreshold, Rank } from '@/api/types'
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
