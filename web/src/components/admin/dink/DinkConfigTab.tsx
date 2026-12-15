import { useEffect, useMemo } from 'react'
import { errorMessage } from '@/api/errors'
import { useDinkConfig, useSaveDinkConfig } from '@/api/hooks/admin'
import { Button, ErrorState, Skeleton, Textarea, useToast } from '@/components/ui'

const formatJson = (value: unknown) => JSON.stringify(value, null, 2)

function parseError(text: string): string | null {
  try {
    JSON.parse(text)
    return null
  } catch (e) {
    return e instanceof Error ? e.message : 'Not valid JSON.'
  }
}

interface Props {
  /** The editor text lives in the page so it survives tab switches. null until first loaded. */
  text: string | null
  onText: (text: string | null) => void
}

/** Raw JSON editor for the document Dink fetches from `GET /api/dink/config`. */
export function DinkConfigTab({ text, onText }: Props) {
  const config = useDinkConfig()
  const save = useSaveDinkConfig()
  const toast = useToast()
  const saved = useMemo(
    () => (config.data === undefined ? null : formatJson(config.data)),
    [config.data],
  )

  const current = text ?? saved
  const error = current === null ? null : parseError(current)
  const dirty = current !== null && saved !== null && current !== saved

  useEffect(() => {
    if (!dirty) return
    const warn = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [dirty])

  if (config.isPending) return <Skeleton className="h-96" />
  if (config.isError)
    return (
      <ErrorState
        error={config.error}
        title="Couldn't load the Dink config"
        onRetry={() => config.refetch()}
      />
    )

  const submit = () => {
    if (current === null || error) return
    save.mutate(JSON.parse(current), {
      onSuccess: () => {
        onText(null)
        toast.success('Dink config saved.')
      },
      onError: (e) => toast.error(errorMessage(e)),
    })
  }

  return (
    <div className="space-y-3">
      <p className="text-muted text-sm">
        The JSON Dink fetches from its Dynamic Config URL (<code>GET /api/dink/config</code>) at
        startup. Paste the <code>::dinkexport</code> output, with webhook URLs pointing at the
        ingest URL from the Token tab.
      </p>
      <Textarea
        aria-label="Dink config JSON"
        rows={28}
        spellCheck={false}
        className="font-mono text-xs"
        value={current ?? ''}
        invalid={error !== null}
        onChange={(e) => onText(e.target.value)}
      />
      {error && (
        <p role="alert" className="text-danger text-sm">
          {error}
        </p>
      )}
      {dirty && !error && <p className="text-warning text-sm">Unsaved changes.</p>}
      <div className="flex flex-wrap gap-2">
        <Button onClick={submit} loading={save.isPending} disabled={!dirty || error !== null}>
          Save config
        </Button>
        <Button
          variant="secondary"
          disabled={error !== null || current === null}
          onClick={() => onText(formatJson(JSON.parse(current!)))}
        >
          Format
        </Button>
        <Button variant="secondary" disabled={!dirty} onClick={() => onText(null)}>
          Revert to saved
        </Button>
      </div>
    </div>
  )
}
