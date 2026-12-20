import { ArrowLeft, History, Lock, Pencil } from 'lucide-react'
import { useState } from 'react'
import { Link, useLocation, useParams } from 'react-router'
import { errorMessage } from '@/api/errors'
import {
  useGuideAction,
  useGuidePage,
  useGuideVersions,
  useRevertGuidePage,
} from '@/api/hooks/guides'
import type { GuidePageResponse } from '@/api/types'
import { WikiMarkdown } from '@/components/guides/WikiMarkdown'
import { PageEditor } from '@/components/guides/PageEditor'
import { SiteNav } from '@/components/layout/SiteNav'
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
  ErrorState,
  PageHeader,
  Skeleton,
  useToast,
} from '@/components/ui'
import { formatDateTime } from '@/lib/format'

function History_({ page }: { page: GuidePageResponse }) {
  const toast = useToast()
  const versions = useGuideVersions(page.id, true)
  const revert = useRevertGuidePage(page.id)
  const [target, setTarget] = useState<number | null>(null)

  if (versions.isPending) return <Skeleton className="h-24" />
  if (versions.isError) return <ErrorState error={versions.error} onRetry={versions.refetch} />

  return (
    <Card padding="none">
      <h2 className="border-line border-b px-5 py-3 font-semibold">History</h2>
      <ul className="divide-line divide-y">
        {versions.data.versions.map((v) => (
          <li
            key={v.version}
            className="flex flex-wrap items-center justify-between gap-3 px-5 py-3"
          >
            <div className="min-w-0 text-sm">
              <p>
                <span className="font-medium">Version {v.version}</span> by {v.author} ·{' '}
                {formatDateTime(v.createdUtc)}
              </p>
              {v.summary && <p className="text-muted">{v.summary}</p>}
            </div>
            {page.canEdit && v.version !== page.version && (
              <Button size="sm" variant="secondary" onClick={() => setTarget(v.version)}>
                Revert to this
              </Button>
            )}
          </li>
        ))}
      </ul>
      <ConfirmDialog
        open={target !== null}
        title={`Revert to version ${target}?`}
        description="The old text is saved as a new version. Nothing is deleted."
        confirmLabel="Revert"
        loading={revert.isPending}
        onCancel={() => setTarget(null)}
        onConfirm={() =>
          revert.mutate(
            { baseVersion: page.version, toVersion: target! },
            {
              onSuccess: () => {
                setTarget(null)
                toast.success('Reverted.')
              },
              onError: (e) => {
                setTarget(null)
                toast.error(errorMessage(e))
              },
            },
          )
        }
      />
    </Card>
  )
}

function PageBody({ page }: { page: GuidePageResponse }) {
  const toast = useToast()
  const action = useGuideAction(page.id)
  const fromRedLink = (useLocation().state as { edit?: boolean } | null)?.edit === true
  const [editing, setEditing] = useState(fromRedLink && page.canEdit)
  const [history, setHistory] = useState(false)

  const run = (a: 'lock' | 'unlock' | 'archive' | 'restore') =>
    action.mutate(a, { onError: (e) => toast.error(errorMessage(e)) })

  return (
    <>
      <Link
        to="/guides"
        className="text-muted hover:text-fg mb-4 inline-flex items-center gap-1 text-sm"
      >
        <ArrowLeft aria-hidden className="size-4" />
        Guides
      </Link>
      <PageHeader
        title={page.name}
        description={`Version ${page.version} by ${page.author} · ${formatDateTime(page.editedUtc)}`}
        actions={
          page.canEdit &&
          !editing && (
            <Button
              leftIcon={<Pencil aria-hidden className="size-4" />}
              onClick={() => setEditing(true)}
            >
              Edit
            </Button>
          )
        }
      />
      <div className="mb-6 flex flex-wrap items-center gap-2">
        <Badge tone="primary">
          {page.kind === 'Guide' ? (page.sectionName ?? 'Guide') : 'Concept'}
        </Badge>
        {page.locked && (
          <Badge>
            <Lock aria-hidden className="mr-1 inline size-3" />
            Locked
          </Badge>
        )}
        {page.archived && <Badge>Archived</Badge>}
        {page.canAdmin && (
          <>
            <Button
              size="sm"
              variant="secondary"
              onClick={() => run(page.locked ? 'unlock' : 'lock')}
            >
              {page.locked ? 'Unlock' : 'Lock'}
            </Button>
            <Button
              size="sm"
              variant="secondary"
              onClick={() => run(page.archived ? 'restore' : 'archive')}
            >
              {page.archived ? 'Restore' : 'Archive'}
            </Button>
          </>
        )}
        <Button
          size="sm"
          variant="ghost"
          leftIcon={<History aria-hidden className="size-4" />}
          onClick={() => setHistory((h) => !h)}
        >
          {history ? 'Hide history' : 'History'}
        </Button>
      </div>

      <Card className="mb-6">
        {editing ? (
          <PageEditor page={page} onDone={() => setEditing(false)} />
        ) : (
          <WikiMarkdown>{page.body}</WikiMarkdown>
        )}
      </Card>

      <section aria-label="Linked from" className="mb-6">
        <h2 className="mb-2 font-semibold">Linked from</h2>
        {page.linkedFrom.length === 0 ? (
          <p className="text-muted text-sm">No other page links here yet.</p>
        ) : (
          <ul className="text-sm">
            {page.linkedFrom.map((l) => (
              <li key={l.id}>
                <Link to={`/guides/${l.id}`} className="text-primary underline">
                  {l.name}
                </Link>
              </li>
            ))}
          </ul>
        )}
      </section>

      {history && <History_ page={page} />}
    </>
  )
}

export function Component() {
  const id = Number(useParams().id)
  const query = useGuidePage(id)
  return (
    <div className="bg-bg min-h-screen">
      <SiteNav />
      <main className="mx-auto max-w-4xl px-4 py-10 sm:px-6 sm:py-14">
        {query.isPending ? (
          <Skeleton className="h-48" />
        ) : query.isError ? (
          <ErrorState
            error={query.error}
            title="Could not load this page"
            onRetry={query.refetch}
          />
        ) : (
          <PageBody key={query.data.id} page={query.data} />
        )}
      </main>
    </div>
  )
}
