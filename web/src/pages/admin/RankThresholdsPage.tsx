import { Plus } from 'lucide-react'
import { useState } from 'react'
import { errorMessage } from '@/api/errors'
import {
  useAddPointRank,
  useDeletePointRank,
  useRankThresholds,
  useRenamePointRank,
  useSetPointRankIcon,
  useUpdateRankThreshold,
} from '@/api/hooks/admin'
import type { Rank } from '@/api/types'
import { useAuth } from '@/auth'
import { hasOwnerAccess } from '@/auth/roles'
import {
  RankThresholdTable,
  RankThresholdTableSkeleton,
} from '@/components/admin/ranks/RankThresholdTable'
import {
  AddRankDialog,
  DeleteRankDialog,
  RankIconDialog,
  RenameRankDialog,
} from '@/components/admin/ranks/RankDialogs'
import { lowestPointRank } from '@/components/admin/ranks/rankThresholds'
import { Button, ErrorState, PageHeader, useToast } from '@/components/ui'
import { rankLabel } from '@/lib/ranks'

function RankThresholdsContent() {
  const thresholds = useRankThresholds()
  const update = useUpdateRankThreshold()
  const add = useAddPointRank()
  const rename = useRenamePointRank()
  const icon = useSetPointRankIcon()
  const remove = useDeletePointRank()
  const toast = useToast()
  const [adding, setAdding] = useState(false)
  const [renaming, setRenaming] = useState<Rank | null>(null)
  const [iconFor, setIconFor] = useState<Rank | null>(null)
  const [deleting, setDeleting] = useState<Rank | null>(null)
  // The whole page is Owner and Site Administrator only, so every rank is editable here.
  const canEdit = () => true
  const canManage = true
  const list = thresholds.data?.thresholds ?? []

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
        thresholds={thresholds.data.thresholds}
        savingRank={update.isPending ? update.variables?.rank : undefined}
        onSave={save}
        canEdit={canEdit}
        lowest={lowestPointRank(list)}
        onRename={canManage ? setRenaming : undefined}
        onIcon={canManage ? setIconFor : undefined}
        onDelete={canManage ? setDeleting : undefined}
      />
    )
  }

  return (
    <>
      <PageHeader
        title="Rank thresholds"
        description="Points a member needs to reach each point rank. No two point ranks share a threshold, and the lowest stays at 0. Administrator and above are assigned, never earned: their thresholds are a guide for promotion. Changes apply right away."
      />

      {canManage && (
        <div className="mb-4 flex justify-end">
          <Button
            onClick={() => {
              add.reset()
              setAdding(true)
            }}
          >
            <Plus aria-hidden className="size-4" />
            Add point rank
          </Button>
        </div>
      )}

      {body}

      {canManage && (
        <>
          <AddRankDialog
            key={String(adding)}
            open={adding}
            thresholds={list}
            loading={add.isPending}
            serverError={add.isError ? errorMessage(add.error) : null}
            onClose={() => setAdding(false)}
            onSubmit={(name, pointsRequired) =>
              add.mutate(
                { name, pointsRequired },
                {
                  onSuccess: () => {
                    setAdding(false)
                    toast.success(`${name} added.`)
                  },
                },
              )
            }
          />
          <RenameRankDialog
            rank={renaming}
            thresholds={list}
            loading={rename.isPending}
            serverError={rename.isError ? errorMessage(rename.error) : null}
            onClose={() => {
              setRenaming(null)
              rename.reset()
            }}
            onSubmit={(rank, name) =>
              rename.mutate(
                { id: rank.id as number, name },
                {
                  onSuccess: () => {
                    setRenaming(null)
                    toast.success(`${rankLabel(rank)} renamed to ${name}.`)
                  },
                },
              )
            }
          />
          <RankIconDialog
            rank={iconFor}
            loading={icon.isPending}
            serverError={icon.isError ? errorMessage(icon.error) : null}
            onClose={() => {
              setIconFor(null)
              icon.reset()
            }}
            onSubmit={(rank, name) =>
              icon.mutate(
                { id: rank.id as number, icon: name },
                {
                  onSuccess: () => {
                    setIconFor(null)
                    toast.success(`${rankLabel(rank)} icon saved.`)
                  },
                },
              )
            }
          />
          <DeleteRankDialog
            rank={deleting}
            thresholds={list}
            loading={remove.isPending}
            serverError={remove.isError ? errorMessage(remove.error) : null}
            onClose={() => {
              setDeleting(null)
              remove.reset()
            }}
            onConfirm={(rank) =>
              remove.mutate(rank.id as number, {
                onSuccess: () => {
                  setDeleting(null)
                  toast.success(`${rankLabel(rank)} deleted.`)
                },
              })
            }
          />
        </>
      )}
    </>
  )
}

export function Component() {
  const { user } = useAuth()

  if (!hasOwnerAccess(user?.appRole)) {
    return (
      <>
        <PageHeader title="Rank thresholds" description="Owner only." />
        <p className="text-muted text-sm">Only the Owner can manage rank thresholds.</p>
      </>
    )
  }

  return <RankThresholdsContent />
}
