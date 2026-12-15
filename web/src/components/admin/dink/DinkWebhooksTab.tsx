import { useState } from 'react'
import { errorMessage } from '@/api/errors'
import {
  useDinkRouting,
  useSetDinkPrimaryWebhook,
  useSetDinkWebhook,
  type DinkTypeWebhook,
} from '@/api/hooks/admin'
import { Badge, Button, Card, ErrorState, Input, Skeleton, useToast } from '@/components/ui'

/** The masked webhook plus Replace/Clear, or an inline URL editor. */
function WebhookEditor({
  label,
  masked,
  emptyText,
  setLabel,
  clearLabel,
  saving,
  onSave,
}: {
  label: string
  masked: string | null
  emptyText: string
  setLabel: string
  clearLabel: string
  saving: boolean
  onSave: (webhookUrl: string, done: () => void) => void
}) {
  const [editing, setEditing] = useState(false)
  const [value, setValue] = useState('')
  const done = () => {
    setEditing(false)
    setValue('')
  }

  if (editing)
    return (
      <div className="flex flex-wrap gap-2">
        <Input
          aria-label={`${label} webhook URL`}
          placeholder="https://discord.com/api/webhooks/…"
          className="max-w-xl flex-1"
          value={value}
          onChange={(e) => setValue(e.target.value)}
        />
        <Button
          loading={saving}
          disabled={!value.trim()}
          onClick={() => onSave(value.trim(), done)}
        >
          Save
        </Button>
        <Button variant="secondary" onClick={done}>
          Cancel
        </Button>
      </div>
    )

  return (
    <div className="flex flex-wrap items-center gap-2">
      <code className="text-muted text-xs">{masked ?? emptyText}</code>
      <Button variant="secondary" size="sm" onClick={() => setEditing(true)}>
        {masked ? 'Replace' : setLabel}
      </Button>
      {masked && (
        <Button variant="ghost" size="sm" loading={saving} onClick={() => onSave('', done)}>
          {clearLabel}
        </Button>
      )}
    </div>
  )
}

function PrimaryCard({ primary }: { primary: { hasWebhook: boolean; webhookMasked: string } }) {
  const set = useSetDinkPrimaryWebhook()
  const toast = useToast()
  return (
    <Card className="mb-4 space-y-2">
      <div className="flex flex-wrap items-center gap-3">
        <h2 className="font-medium">Primary webhook</h2>
        {!primary.hasWebhook && <Badge tone="warning">Not set</Badge>}
      </div>
      <p className="text-muted text-sm">
        Every type goes here unless it has its own webhook below.
      </p>
      <WebhookEditor
        label="Primary"
        masked={primary.hasWebhook ? primary.webhookMasked : null}
        emptyText="No Primary webhook: types without their own webhook are dropped"
        setLabel="Set webhook"
        clearLabel="Clear"
        saving={set.isPending}
        onSave={(webhookUrl, done) =>
          set.mutate(webhookUrl, {
            onSuccess: () => {
              done()
              toast.success(webhookUrl ? 'Primary webhook saved.' : 'Primary webhook cleared.')
            },
            onError: (e) => toast.error(errorMessage(e)),
          })
        }
      />
    </Card>
  )
}

function TypeRow({ item, hasPrimary }: { item: DinkTypeWebhook; hasPrimary: boolean }) {
  const set = useSetDinkWebhook()
  const toast = useToast()

  const save = (webhookUrl: string, drop: boolean, message: string, done?: () => void) =>
    set.mutate(
      { type: item.type, webhookUrl, drop },
      {
        onSuccess: () => {
          done?.()
          toast.success(message)
        },
        onError: (e) => toast.error(errorMessage(e)),
      },
    )

  const sendsNowhere = !item.drop && !item.hasOverride && !hasPrimary

  return (
    <li className="border-line space-y-2 border-b py-3 last:border-b-0">
      <div className="flex flex-wrap items-center gap-3">
        <span className="font-medium">{item.label}</span>
        <code className="text-muted text-xs">{item.type}</code>
        {item.drop || sendsNowhere ? (
          <Badge tone="warning">Dropped</Badge>
        ) : item.hasOverride ? (
          <Badge tone="success">Own webhook</Badge>
        ) : (
          <Badge tone="neutral">Uses Primary</Badge>
        )}
        <Button
          variant="ghost"
          size="sm"
          className="ml-auto"
          loading={set.isPending}
          onClick={() =>
            save(
              '',
              !item.drop,
              item.drop ? `${item.label} is on again.` : `${item.label} will be dropped.`,
            )
          }
        >
          {item.drop ? 'Stop dropping' : 'Drop'}
        </Button>
      </div>
      {!item.drop && (
        <WebhookEditor
          label={item.label}
          masked={item.hasOverride ? item.webhookMasked : null}
          emptyText="Uses Primary"
          setLabel="Override"
          clearLabel="Use Primary"
          saving={set.isPending}
          onSave={(webhookUrl, done) =>
            save(
              webhookUrl,
              false,
              webhookUrl ? `${item.label} webhook saved.` : `${item.label} now uses Primary.`,
              done,
            )
          }
        />
      )}
    </li>
  )
}

export function DinkWebhooksTab() {
  const routing = useDinkRouting()
  if (routing.isPending) return <Skeleton className="h-64" />
  if (routing.isError)
    return (
      <ErrorState
        error={routing.error}
        title="Couldn't load the webhooks"
        onRetry={() => routing.refetch()}
      />
    )
  // An API still on the previous release answers without `primary`; show it as not set, not a blank page.
  const primary = routing.data.primary ?? { hasWebhook: false, webhookMasked: '' }
  return (
    <div>
      <PrimaryCard primary={primary} />
      <Card>
        <p className="text-muted mb-2 text-sm">
          Leave a type on Primary, or give it its own webhook to override it. Drop switches a type
          off: it is accepted and logged, but never sent. The list of types is fixed in code.
        </p>
        <ul>
          {routing.data.types.map((t) => (
            <TypeRow key={t.type} item={t} hasPrimary={primary.hasWebhook} />
          ))}
        </ul>
      </Card>
    </div>
  )
}
