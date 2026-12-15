import { Info } from 'lucide-react'
import { errorMessage } from '@/api/errors'
import { useRankThresholds, useUpdateRankThreshold } from '@/api/hooks/admin'
import type { Rank } from '@/api/types'
import { useAuth } from '@/auth'
import { hasOwnerAccess } from '@/auth/roles'
import { isPointRank } from '@/lib/ranks'
import {
  RankThresholdTable,
  RankThresholdTableSkeleton,
} from '@/components/admin/ranks/RankThresholdTable'
import { ErrorState, PageHeader, useToast } from '@/components/ui'
import { rankLabel } from '@/lib/ranks'

export function Component() {
  const thresholds = useRankThresholds()
  const update = useUpdateRankThreshold()
  const toast = useToast()
  const { user: viewer } = useAuth()
  // Any admin edits point ranks; staff-rank thresholds are Owner-level only.
  const canEdit = (rank: Rank) => isPointRank(rank) || hasOwnerAccess(viewer?.appRole)

  const saved = new Map<Rank, number>(
    (thresholds.data?.thresholds ?? []).map((t): [Rank, number] => [t.rank, t.pointsRequired]),
  )

  const save = (rank: Rank, pointsRequired: number) =>
    update.mutate(
      { rank, pointsRequired },
      {
        onSuccess: () => toast.success(`${rankLabel(rank)} threshold saved.`),
        onError: (e) => toast.error(errorMessage(e)),
      },
    )

  let body
  if (thresholds.isPending) {
    body = <RankThresholdTableSkeleton />
  } else if (thresholds.isError) {
    body = (
      <ErrorState
        error={thresholds.error}
        title="Couldn't load rank thresholds"
        onRetry={() => thresholds.refetch()}
      />
    )
  } else {
    body = (
      <RankThresholdTable
        saved={saved}
        savingRank={update.isPending ? update.variables?.rank : undefined}
        onSave={save}
        canEdit={canEdit}
      />
    )
  }

  return (
    <>
      <PageHeader
        title="Rank thresholds"
        description="Points a member needs to reach each point rank, Bronze to Dragonstone. Administrator and above are assigned, never earned: their thresholds are a guide for promotion, and only the Owner can change them."
      />

      <div className="border-line bg-raised/60 text-muted mb-4 flex items-start gap-3 rounded-lg border p-3 text-sm">
        <Info aria-hidden className="text-primary mt-0.5 size-4 shrink-0" />
        <p>
          Saved changes are stored right away, but rank resolution only uses them after the API
          restarts.
        </p>
      </div>

      {body}
    </>
  )
}
