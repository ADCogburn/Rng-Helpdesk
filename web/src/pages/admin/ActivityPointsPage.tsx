import { useState, type FormEvent } from 'react'
import { errorMessage } from '@/api/errors'
import {
  useActivityPointsSettings,
  useSaveActivityPointsSettings,
  type ActivityPointsSettings,
} from '@/api/hooks/admin'
import { useAuth } from '@/auth'
import { hasOwnerAccess } from '@/auth/roles'
import {
  Button,
  Card,
  ErrorState,
  FormField,
  Input,
  PageHeader,
  Skeleton,
  useToast,
} from '@/components/ui'

const isWhole = (text: string) => /^\d+$/.test(text.trim()) && Number(text) >= 1

function SettingsForm({ settings }: { settings: ActivityPointsSettings }) {
  const save = useSaveActivityPointsSettings()
  const toast = useToast()
  const [xp, setXp] = useState(String(settings.minimumXp))
  const [points, setPoints] = useState(String(settings.points))
  const xpError = isWhole(xp) ? null : 'Enter a whole number, 1 or more.'
  const pointsError = isWhole(points) ? null : 'Enter a whole number, 1 or more.'
  const unchanged = xp === String(settings.minimumXp) && points === String(settings.points)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (xpError || pointsError) return
    save.mutate(
      { minimumXp: Number(xp), points: Number(points) },
      {
        onSuccess: () => toast.success('Activity points settings saved.'),
        onError: (err) => toast.error(errorMessage(err)),
      },
    )
  }

  return (
    <Card>
      <form onSubmit={submit} className="max-w-md space-y-4">
        <FormField
          label="Minimum XP gained in the month"
          hint="A member's best single RuneScape account (from Wise Old Man) must gain at least this much overall XP."
          error={xpError}
        >
          {(control) => (
            <Input
              {...control}
              inputMode="numeric"
              value={xp}
              onChange={(e) => setXp(e.target.value)}
            />
          )}
        </FormField>
        <FormField label="Clan points awarded" error={pointsError}>
          {(control) => (
            <Input
              {...control}
              inputMode="numeric"
              value={points}
              onChange={(e) => setPoints(e.target.value)}
            />
          )}
        </FormField>
        {settings.updatedBy && settings.updatedUtc && (
          <p className="text-muted text-sm">
            Last saved by {settings.updatedBy} on {new Date(settings.updatedUtc).toLocaleString()}.
          </p>
        )}
        <Button
          type="submit"
          loading={save.isPending}
          disabled={unchanged || !!xpError || !!pointsError}
        >
          Save
        </Button>
      </form>
    </Card>
  )
}

function ActivityPoints() {
  const settings = useActivityPointsSettings()
  if (settings.isPending) return <Skeleton className="h-64" />
  if (settings.isError)
    return (
      <ErrorState
        error={settings.error}
        title="Couldn't load the settings"
        onRetry={() => settings.refetch()}
      />
    )
  return <SettingsForm settings={settings.data} />
}

export function Component() {
  const { user } = useAuth()
  return (
    <>
      <PageHeader
        title="Activity points"
        description="On the 1st of each month (UTC), active members who gained enough overall XP last month on one RuneScape account get clan points, and a DM. Owner only."
      />
      {hasOwnerAccess(user?.appRole) ? (
        <ActivityPoints />
      ) : (
        <p className="text-muted text-sm">Only the Owner can manage activity points.</p>
      )}
    </>
  )
}
