import { useState } from 'react'
import { errorMessage } from '@/api/errors'
import { useDinkRouting, useSetDinkWebhook, type DinkTypeWebhook } from '@/api/hooks/admin'
import { Badge, Button, Card, ErrorState, Input, Skeleton, useToast } from '@/components/ui'

function WebhookRow({ item }: { item: DinkTypeWebhook }) {
  const set = useSetDinkWebhook()
  const toast = useToast()
  const [editing, setEditing] = useState(false)
  const [value, setValue] = useState('')

  const submit = (webhookUrl: string) =>
    set.mutate(
      { type: item.type, webhookUrl },
      {
        onSuccess: () => {
          setEditing(false)
          setValue('')
          toast.success(
            webhookUrl ? `${item.label} webhook saved.` : `${item.label} will be dropped.`,
          )
        },
        onError: (e) => toast.error(errorMessage(e)),
      },
    )

  return (
    <li className="border-line space-y-2 border-b py-3 last:border-b-0">
      <div className="flex flex-wrap items-center gap-3">
        <span className="font-medium">{item.label}</span>
        <code className="text-muted text-xs">{item.type}</code>
        {item.hasWebhook ? (
          <Badge tone="success">Relayed</Badge>
        ) : (
          <Badge tone="warning">Dropped</Badge>
        )}
      </div>
      {editing ? (
        <div className="flex flex-wrap gap-2">
          <Input
            aria-label={`${item.label} webhook URL`}
            placeholder="https://discord.com/api/webhooks/…"
            className="max-w-xl flex-1"
            value={value}
            onChange={(e) => setValue(e.target.value)}
          />
          <Button
            loading={set.isPending}
            disabled={!value.trim()}
            onClick={() => submit(value.trim())}
          >
            Save
          </Button>
          <Button variant="secondary" onClick={() => setEditing(false)}>
            Cancel
          </Button>
        </div>
      ) : (
        <div className="flex flex-wrap items-center gap-2">
          <code className="text-muted text-xs">
            {item.hasWebhook
              ? item.webhookMasked
              : 'No webhook: notifications of this type are dropped'}
          </code>
          <Button variant="secondary" size="sm" onClick={() => setEditing(true)}>
            {item.hasWebhook ? 'Replace' : 'Set webhook'}
          </Button>
          {item.hasWebhook && (
            <Button variant="ghost" size="sm" loading={set.isPending} onClick={() => submit('')}>
              Clear
            </Button>
          )}
        </div>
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
  return (
    <Card>
      <p className="text-muted mb-2 text-sm">
        Each Dink notification type relays to one Discord webhook. A type without a webhook is
        accepted and logged, but never sent. The list of types is fixed in code.
      </p>
      <ul>
        {routing.data.types.map((t) => (
          <WebhookRow key={t.type} item={t} />
        ))}
      </ul>
    </Card>
  )
}
