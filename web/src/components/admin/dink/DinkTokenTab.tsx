import { useState } from 'react'
import { errorMessage } from '@/api/errors'
import { useDinkTokenStatus, useRotateDinkToken } from '@/api/hooks/admin'
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
  ErrorState,
  Input,
  Skeleton,
  useToast,
} from '@/components/ui'
import { formatDateTime } from './format'

export function DinkTokenTab() {
  const status = useDinkTokenStatus()
  const rotate = useRotateDinkToken()
  const toast = useToast()
  const [confirming, setConfirming] = useState(false)
  const [url, setUrl] = useState<string | null>(null)

  if (status.isPending) return <Skeleton className="h-32" />
  if (status.isError)
    return (
      <ErrorState
        error={status.error}
        title="Couldn't load the token"
        onRetry={() => status.refetch()}
      />
    )

  const doRotate = () =>
    rotate.mutate(undefined, {
      onSuccess: ({ token }) => {
        setConfirming(false)
        setUrl(`${window.location.origin}/api/dink/ingest/${token}`)
      },
      onError: (e) => {
        setConfirming(false)
        toast.error(errorMessage(e))
      },
    })

  const copy = async () => {
    if (!url) return
    try {
      await navigator.clipboard.writeText(url)
      toast.success('Ingest URL copied.')
    } catch {
      toast.error('Could not copy. Select the URL and copy it by hand.')
    }
  }

  return (
    <div className="space-y-4">
      <Card className="space-y-3">
        <div className="flex flex-wrap items-center gap-3">
          {status.data.exists ? (
            <Badge tone="success">Token issued</Badge>
          ) : (
            <Badge tone="warning">No token: every request is rejected</Badge>
          )}
          {status.data.rotatedUtc && (
            <span className="text-muted text-sm">
              Last rotated {formatDateTime(status.data.rotatedUtc)}
            </span>
          )}
        </div>
        <p className="text-muted text-sm">
          The token is the last part of the ingest URL that goes into each webhook in the Dink
          config. Only its hash is stored, so it cannot be shown again after rotating.
        </p>
        <Button onClick={() => setConfirming(true)}>
          {status.data.exists ? 'Rotate token' : 'Issue token'}
        </Button>
      </Card>

      {url && (
        <Card className="space-y-3">
          <p className="text-sm font-medium">New ingest URL (shown once)</p>
          <div className="flex gap-2">
            <Input aria-label="Ingest URL" readOnly value={url} className="font-mono text-xs" />
            <Button variant="secondary" onClick={copy}>
              Copy
            </Button>
          </div>
          <p className="text-warning text-sm">
            Update the Dink config with this URL. Leaving this page discards it.
          </p>
        </Card>
      )}

      <ConfirmDialog
        open={confirming}
        title={status.data.exists ? 'Rotate the ingest token?' : 'Issue an ingest token?'}
        description={
          status.data.exists
            ? 'The current ingest URL stops working immediately, so every Dink client rejects until its config uses the new URL.'
            : 'Dink requests are accepted once the URL is in the Dink config.'
        }
        confirmLabel={status.data.exists ? 'Rotate' : 'Issue'}
        tone={status.data.exists ? 'danger' : 'default'}
        loading={rotate.isPending}
        onConfirm={doRotate}
        onCancel={() => setConfirming(false)}
      />
    </div>
  )
}
