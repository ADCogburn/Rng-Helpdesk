import { useState } from 'react'
import { errorMessage } from '@/api/errors'
import { useDinkConfig, useSaveDinkConfig } from '@/api/hooks/admin'
import { useAuth } from '@/auth'
import { hasOwnerAccess } from '@/auth/roles'
import { Button, ErrorState, PageHeader, Skeleton, Textarea, useToast } from '@/components/ui'

function Editor({ initial }: { initial: unknown }) {
  const save = useSaveDinkConfig()
  const toast = useToast()
  const [text, setText] = useState(() => JSON.stringify(initial, null, 2))
  const [parseError, setParseError] = useState<string | null>(null)

  const submit = () => {
    let parsed: unknown
    try {
      parsed = JSON.parse(text)
    } catch (e) {
      setParseError(e instanceof Error ? e.message : 'Not valid JSON.')
      return
    }
    setParseError(null)
    save.mutate(parsed, {
      onSuccess: () => {
        setText(JSON.stringify(parsed, null, 2))
        toast.success('Dink config saved.')
      },
      onError: (e) => toast.error(errorMessage(e)),
    })
  }

  return (
    <div className="space-y-3">
      <Textarea
        aria-label="Dink config JSON"
        rows={28}
        spellCheck={false}
        className="font-mono text-xs"
        value={text}
        invalid={parseError !== null}
        onChange={(e) => {
          setText(e.target.value)
          setParseError(null)
        }}
      />
      {parseError && (
        <p role="alert" className="text-danger text-sm">
          {parseError}
        </p>
      )}
      <Button onClick={submit} loading={save.isPending}>
        Save config
      </Button>
    </div>
  )
}

export function Component() {
  const { user } = useAuth()
  const canEdit = hasOwnerAccess(user?.appRole)
  const config = useDinkConfig(canEdit)

  let body
  if (!canEdit) {
    body = <p className="text-muted text-sm">Only the Owner can edit the Dink config.</p>
  } else if (config.isPending) {
    body = <Skeleton className="h-96" />
  } else if (config.isError) {
    body = (
      <ErrorState
        error={config.error}
        title="Couldn't load the Dink config"
        onRetry={() => config.refetch()}
      />
    )
  } else {
    body = <Editor initial={config.data} />
  }

  return (
    <>
      <PageHeader
        title="Dink config"
        description="The JSON Dink fetches from its Dynamic Config URL (GET /api/dink/config) at startup. Paste the ::dinkexport output, with webhook URLs pointing at the ingest endpoint. Owner only."
      />
      {body}
    </>
  )
}
