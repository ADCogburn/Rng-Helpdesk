import { useState } from 'react'
import { ALL_RANKS, type Rank } from '@/api/types'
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
import {
  canSaveThreshold,
  neighboursOf,
  parseThresholdDraft,
  validateThreshold,
  type ThresholdNeighbours,
} from './rankThresholds'

export interface RankThresholdTableProps {
  /** Saved `pointsRequired` per rank, as returned by the API. */
  saved: ReadonlyMap<Rank, number>
  /** The rank whose save is in flight, if any. */
  savingRank?: Rank
  onSave: (rank: Rank, pointsRequired: number) => void
  /** Whether the viewer may edit this rank's threshold; read-only rows show the value only. */
  canEdit: (rank: Rank) => boolean
}

function ThresholdRow({
  rank,
  saved,
  savingRank,
  neighbours,
  onSave,
  editable,
}: {
  rank: Rank
  saved: number | undefined
  savingRank?: Rank
  neighbours: ThresholdNeighbours
  onSave: (rank: Rank, pointsRequired: number) => void
  editable: boolean
}) {
  const [draft, setDraft] = useState(saved === undefined ? '' : String(saved))
  const touched = draft.trim() !== (saved === undefined ? '' : String(saved))
  const error = touched ? validateThreshold(draft, neighbours) : null
  const saving = savingRank === rank
  const canSave = !saving && canSaveThreshold(draft, saved, neighbours)
  const errorId = `threshold-${rank}-error`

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
            aria-label={`${rank} points required`}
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
      </Td>
    </Tr>
  )
}

export function RankThresholdTable({
  saved,
  savingRank,
  onSave,
  canEdit,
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
        {ALL_RANKS.map((rank) => (
          <ThresholdRow
            // Remounting on a saved-value change resets the draft to the new server value.
            key={`${rank}:${saved.get(rank) ?? ''}`}
            rank={rank}
            saved={saved.get(rank)}
            savingRank={savingRank}
            neighbours={neighboursOf(rank, saved)}
            onSave={onSave}
            editable={canEdit(rank)}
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
      {Array.from({ length: ALL_RANKS.length }, (_, i) => (
        <Skeleton key={i} className="h-12" />
      ))}
    </div>
  )
}
