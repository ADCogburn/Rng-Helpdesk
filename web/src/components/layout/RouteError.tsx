import { useEffect, useState } from 'react'
import { isRouteErrorResponse, useRouteError } from 'react-router'
import { Button, Spinner } from '@/components/ui'
import {
  canReloadForStaleChunk,
  isChunkLoadError,
  page,
  reloadForStaleChunk,
} from '@/lib/staleChunk'

/** Root error boundary. A chunk missing after a deploy reloads the page once; anything else gets a retry button. */
export function RouteError() {
  const error = useRouteError()
  const staleChunk = isChunkLoadError(error)
  const [reloading] = useState(() => staleChunk && canReloadForStaleChunk())

  useEffect(() => {
    if (reloading) reloadForStaleChunk()
  }, [reloading])

  if (reloading) {
    return (
      <div className="flex min-h-screen items-center justify-center">
        <Spinner size="lg" label="Loading the latest version" />
      </div>
    )
  }

  if (!staleChunk) console.error(error)
  const detail = isRouteErrorResponse(error) ? `${error.status} ${error.statusText}` : undefined

  return (
    <main className="mx-auto flex min-h-screen max-w-md flex-col items-center justify-center gap-4 p-6 text-center">
      <h1 className="text-2xl font-semibold">Something went wrong</h1>
      <p className="text-muted">
        {staleChunk
          ? 'The site was updated while this page was open. Reload to get the latest version.'
          : 'An unexpected error stopped this page from loading.'}
      </p>
      {detail && <p className="text-muted text-sm">{detail}</p>}
      <Button onClick={page.reload}>Reload</Button>
    </main>
  )
}
