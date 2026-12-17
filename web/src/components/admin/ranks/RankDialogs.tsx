import { useState } from 'react'
import type { AdminRankThreshold, Rank } from '@/api/types'
import { Button, ConfirmDialog, Dialog, FormField, Input } from '@/components/ui'
import { RANK_ICON_NAMES, RANK_ICONS, presetIcon } from '@/lib/rankIcons'
import { cn } from '@/lib/cn'
import { rankLabel } from '@/lib/ranks'
import {
  MAX_RANK_NAME_LENGTH,
  nextLowerPointRank,
  parseThresholdDraft,
  validateRankName,
  validateThreshold,
} from './rankThresholds'

export function AddRankDialog({
  open,
  thresholds,
  loading,
  serverError,
  onSubmit,
  onClose,
}: {
  open: boolean
  thresholds: readonly AdminRankThreshold[]
  loading: boolean
  serverError?: string | null
  onSubmit: (name: string, pointsRequired: number) => void
  onClose: () => void
}) {
  const [name, setName] = useState('')
  const [points, setPoints] = useState('')
  const nameError = name ? validateRankName(name, thresholds) : null
  // A new rank has no saved threshold yet, so only duplicates and number format apply.
  const newRank: Rank = { id: -1, name: name.trim() }
  const pointsError = points ? validateThreshold(points, newRank, thresholds) : null
  const value = parseThresholdDraft(points)
  const valid =
    !!name.trim() && !validateRankName(name, thresholds) && value !== null && !pointsError

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title="Add point rank"
      description="The new rank is placed on the ladder by its points and applies right away."
      dismissible={!loading}
      footer={
        <>
          <Button variant="ghost" onClick={onClose} disabled={loading}>
            Cancel
          </Button>
          <Button
            loading={loading}
            disabled={!valid}
            onClick={() => value !== null && onSubmit(name.trim(), value)}
          >
            Add rank
          </Button>
        </>
      }
    >
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          if (valid && value !== null && !loading) onSubmit(name.trim(), value)
        }}
      >
        <FormField label="Name" error={nameError} required>
          {(c) => (
            <Input
              {...c}
              value={name}
              maxLength={MAX_RANK_NAME_LENGTH}
              onChange={(e) => setName(e.target.value)}
            />
          )}
        </FormField>
        <FormField label="Points required" error={pointsError} required>
          {(c) => (
            <Input
              {...c}
              type="number"
              min={0}
              step={1}
              inputMode="numeric"
              value={points}
              onChange={(e) => setPoints(e.target.value)}
            />
          )}
        </FormField>
        {serverError && (
          <p role="alert" className="text-danger text-sm">
            {serverError}
          </p>
        )}
        <button type="submit" hidden />
      </form>
    </Dialog>
  )
}

export function RenameRankDialog({
  rank,
  thresholds,
  loading,
  serverError,
  onSubmit,
  onClose,
}: {
  rank: Rank | null
  thresholds: readonly AdminRankThreshold[]
  loading: boolean
  serverError?: string | null
  onSubmit: (rank: Rank, name: string) => void
  onClose: () => void
}) {
  if (!rank) return null
  return (
    <RenameForm
      key={rank.id}
      rank={rank}
      thresholds={thresholds}
      loading={loading}
      serverError={serverError}
      onSubmit={onSubmit}
      onClose={onClose}
    />
  )
}

function RenameForm({
  rank,
  thresholds,
  loading,
  serverError,
  onSubmit,
  onClose,
}: {
  rank: Rank
  thresholds: readonly AdminRankThreshold[]
  loading: boolean
  serverError?: string | null
  onSubmit: (rank: Rank, name: string) => void
  onClose: () => void
}) {
  const [name, setName] = useState(rank.name)
  const error = validateRankName(name, thresholds, rank)
  const valid = !error && name.trim() !== rank.name
  return (
    <Dialog
      open
      onClose={onClose}
      title={`Rename ${rankLabel(rank)}`}
      description="Members and point history show the new name right away."
      dismissible={!loading}
      footer={
        <>
          <Button variant="ghost" onClick={onClose} disabled={loading}>
            Cancel
          </Button>
          <Button loading={loading} disabled={!valid} onClick={() => onSubmit(rank, name.trim())}>
            Rename
          </Button>
        </>
      }
    >
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          if (valid && !loading) onSubmit(rank, name.trim())
        }}
      >
        <FormField label="Name" error={name === rank.name ? null : error} required>
          {(c) => (
            <Input
              {...c}
              value={name}
              maxLength={MAX_RANK_NAME_LENGTH}
              onChange={(e) => setName(e.target.value)}
            />
          )}
        </FormField>
        {serverError && (
          <p role="alert" className="text-danger text-sm">
            {serverError}
          </p>
        )}
        <button type="submit" hidden />
      </form>
    </Dialog>
  )
}

export function DeleteRankDialog({
  rank,
  thresholds,
  loading,
  serverError,
  onConfirm,
  onClose,
}: {
  rank: Rank | null
  thresholds: readonly AdminRankThreshold[]
  loading: boolean
  serverError?: string | null
  onConfirm: (rank: Rank) => void
  onClose: () => void
}) {
  const next = rank ? nextLowerPointRank(thresholds, rank) : null
  return (
    <ConfirmDialog
      open={!!rank}
      title={rank ? `Delete ${rankLabel(rank)}?` : 'Delete rank?'}
      description={
        rank && (
          <>
            Members who hold {rankLabel(rank)} drop to{' '}
            {next ? rankLabel(next) : 'the next lower rank'}. This applies right away and can't be
            undone.
          </>
        )
      }
      confirmLabel="Delete rank"
      tone="danger"
      loading={loading}
      onConfirm={() => rank && onConfirm(rank)}
      onCancel={onClose}
    >
      {serverError && (
        <p role="alert" className="text-danger text-sm">
          {serverError}
        </p>
      )}
    </ConfirmDialog>
  )
}

export function RankIconDialog({
  rank,
  loading,
  serverError,
  onSubmit,
  onClose,
}: {
  rank: Rank | null
  loading: boolean
  serverError?: string | null
  /** `null` clears the icon back to the default gem. */
  onSubmit: (rank: Rank, icon: string | null) => void
  onClose: () => void
}) {
  if (!rank) return null
  return (
    <Dialog
      open
      onClose={onClose}
      title={`Icon for ${rankLabel(rank)}`}
      description="Shown on this rank's badge everywhere, including the public pages."
      dismissible={!loading}
      footer={
        <Button variant="ghost" onClick={onClose} disabled={loading}>
          Close
        </Button>
      }
    >
      <div className="space-y-3">
        <div role="group" aria-label="Rank icon" className="grid grid-cols-7 gap-2">
          {RANK_ICON_NAMES.map((name) => {
            const Icon = RANK_ICONS[name]
            // Gem is the default, so it stands for "no icon" and is stored as null.
            const selected = presetIcon(rank.icon) === Icon
            return (
              <button
                key={name}
                type="button"
                title={name}
                aria-label={name}
                aria-pressed={selected}
                disabled={loading}
                onClick={() => onSubmit(rank, name === 'Gem' ? null : name)}
                className={cn(
                  'border-line hover:bg-raised flex items-center justify-center rounded-md border p-2',
                  selected && 'border-primary bg-raised',
                )}
              >
                <Icon aria-hidden className="size-5" />
              </button>
            )
          })}
        </div>
        {serverError && (
          <p role="alert" className="text-danger text-sm">
            {serverError}
          </p>
        )}
      </div>
    </Dialog>
  )
}
