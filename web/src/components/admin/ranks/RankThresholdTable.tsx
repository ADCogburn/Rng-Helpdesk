import { useState } from 'react'
import type { AdminRankThreshold, Rank } from '@/api/types'
import {
  Button,
  Input,
  RankBadge,
  Skeleton,
  Table,
  TableBody,
  TableHead,
  Td,
  Th,
  Tr,
} from '@/components/ui'
import { formatNumber } from '@/lib/format'
import { isPointRank, rankKey, rankLabel } from '@/lib/ranks'
import { canSaveThreshold, parseThresholdDraft, validateThreshold } from './rankThresholds'

export interface RankThresholdTableProps {
  /** Every rank with its saved `pointsRequired`, as returned by the API. */
  thresholds: readonly AdminRankThreshold[]
  /** The rank whose save is in flight, if any. */
  savingRank?: Rank
  onSave: (rank: Rank, pointsRequired: number) => void
  /** Whether the viewer may edit this rank's threshold; read-only rows show the value only. */
  canEdit: (rank: Rank) => boolean
  /** Owner-level only: when set, point-rank rows get Rename and Delete. */
  onRename?: (rank: Rank) => void
  onIcon?: (rank: Rank) => void
  onDelete?: (rank: Rank) => void
  /** The lowest point rank, which cannot be deleted. */
  lowest?: Rank | null
}

function ThresholdRow({
  rank,
  saved,
  savingRank,
  thresholds,
  onSave,
  editable,
  onRename,
  onIcon,
  onDelete,
  isLowest,
}: {
  rank: Rank
  saved: number | undefined
  savingRank?: Rank
  thresholds: readonly AdminRankThreshold[]
  onSave: (rank: Rank, pointsRequired: number) => void
  editable: boolean
  onRename?: (rank: Rank) => void
  onIcon?: (rank: Rank) => void
  onDelete?: (rank: Rank) => void
  isLowest: boolean
}) {
  const [draft, setDraft] = useState(saved === undefined ? '' : String(saved))
  const touched = draft.trim() !== (saved === undefined ? '' : String(saved))
  const error = touched ? validateThreshold(draft, rank, thresholds) : null
  const saving = !!savingRank && rankKey(savingRank) === rankKey(rank)
  const canSave = !saving && canSaveThreshold(draft, saved, rank, thresholds)
  const errorId = `threshold-${rankKey(rank)}-error`

  return (
    <Tr>
      <Td>
        <RankBadge rank={rank} size="sm" />
      </Td>
      <Td align="right" numeric>
        {saved === undefined ? <span className="text-muted">Not set</span> : formatNumber(saved)}
      </Td>
      <Td>
        {!editable ? (
          <span className="text-muted text-sm">Owner only</span>
        ) : (
          <Input
            type="number"
            min={0}
            step={1}
            inputMode="numeric"
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            invalid={!!error}
            aria-label={`${rankLabel(rank)} points required`}
            aria-describedby={error ? errorId : undefined}
            className="w-36 tabular-nums"
          />
        )}
        {editable && error && (
          <p id={errorId} className="text-danger mt-1 text-xs">
            {error}
          </p>
        )}
      </Td>
      <Td align="right">
        <div className="flex justify-end gap-2">
          {editable && (
            <Button
              variant="secondary"
              size="sm"
              disabled={!canSave}
              loading={saving}
              onClick={() => {
                const value = parseThresholdDraft(draft)
                if (value !== null && canSave) onSave(rank, value)
              }}
            >
              Save
            </Button>
          )}
          {isPointRank(rank) && onRename && (
            <Button
              variant="ghost"
              size="sm"
              aria-label={`Rename ${rankLabel(rank)}`}
              onClick={() => onRename(rank)}
            >
              Rename
            </Button>
          )}
          {isPointRank(rank) && onIcon && (
            <Button
              variant="ghost"
              size="sm"
              aria-label={`Change icon for ${rankLabel(rank)}`}
              onClick={() => onIcon(rank)}
            >
              Icon
            </Button>
          )}
          {isPointRank(rank) && onDelete && (
            <Button
              variant="ghost"
              size="sm"
              disabled={isLowest}
              title={isLowest ? 'The lowest rank cannot be deleted' : undefined}
              aria-label={`Delete ${rankLabel(rank)}`}
              onClick={() => onDelete(rank)}
            >
              Delete
            </Button>
          )}
        </div>
      </Td>
    </Tr>
  )
}

export function RankThresholdTable({
  thresholds,
  savingRank,
  onSave,
  canEdit,
  onRename,
  onIcon,
  onDelete,
  lowest,
}: RankThresholdTableProps) {
  return (
    <Table>
      <TableHead>
        <tr>
          <Th>Rank</Th>
          <Th align="right">Current points</Th>
          <Th>New threshold</Th>
          <Th align="right">
            <span className="sr-only">Actions</span>
          </Th>
        </tr>
      </TableHead>
      <TableBody>
        {thresholds.map(({ rank, pointsRequired }) => (
          <ThresholdRow
            // Remounting on a saved-value change resets the draft to the new server value.
            key={`${rankKey(rank)}:${pointsRequired}`}
            rank={rank}
            saved={pointsRequired}
            savingRank={savingRank}
            thresholds={thresholds}
            onSave={onSave}
            editable={canEdit(rank)}
            onRename={onRename}
            onIcon={onIcon}
            onDelete={onDelete}
            isLowest={!!lowest && rankKey(lowest) === rankKey(rank)}
          />
        ))}
      </TableBody>
    </Table>
  )
}

/** Placeholder rows shown while the thresholds load. */
export function RankThresholdTableSkeleton() {
  return (
    <div className="space-y-2" aria-busy="true">
      {Array.from({ length: 12 }, (_, i) => (
        <Skeleton key={i} className="h-12" />
      ))}
    </div>
  )
}
