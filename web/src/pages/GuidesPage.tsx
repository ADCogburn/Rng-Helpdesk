import { ChevronRight, Lock, Plus, Search } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { errorMessage } from '@/api/errors'
import {
  useGuides,
  useGuideSettings,
  useSetDisplayName,
  useSetGuideMinimumRank,
} from '@/api/hooks/guides'
import { useRankThresholds } from '@/api/hooks/admin'
import type { GuideRef, GuidesResponse } from '@/api/types'
import { useAuth } from '@/auth'
import { hasOwnerAccess } from '@/auth/roles'
import { NewPageDialog } from '@/components/guides/NewPageDialog'
import { SectionManager } from '@/components/guides/SectionManager'
import { SiteNav } from '@/components/layout/SiteNav'
import {
  Button,
  Card,
  EmptyState,
  ErrorState,
  FormField,
  Input,
  PageHeader,
  Select,
  Skeleton,
  useToast,
} from '@/components/ui'
import { cn } from '@/lib/cn'

function GuideLink({ guide }: { guide: GuideRef }) {
  return (
    <li>
      <Link
        to={`/guides/${guide.id}`}
        className="hover:text-primary inline-flex items-center gap-1.5 py-1"
      >
        {guide.name}
        {guide.locked && <Lock aria-label="Locked" className="text-muted size-3.5" />}
      </Link>
    </li>
  )
}

/** One button per section; its guides slide out below it. */
function SectionButton({ name, guides }: { name: string; guides: GuideRef[] }) {
  const [open, setOpen] = useState(false)
  return (
    <Card padding="none">
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        className="flex w-full items-center justify-between gap-3 px-5 py-4 text-left text-lg font-semibold"
      >
        <span>
          {name} <span className="text-muted text-sm font-normal">({guides.length})</span>
        </span>
        <ChevronRight
          aria-hidden
          className={cn('size-5 transition-transform', open && 'rotate-90')}
        />
      </button>
      <div
        className={cn(
          'grid transition-[grid-template-rows,opacity] duration-300',
          open ? 'grid-rows-[1fr] opacity-100' : 'grid-rows-[0fr] opacity-0',
        )}
      >
        <div className="overflow-hidden" inert={!open}>
          {guides.length === 0 ? (
            <p className="text-muted px-5 pb-4">No guides here yet.</p>
          ) : (
            <ul className="px-5 pb-4">
              {guides.map((g) => (
                <GuideLink key={g.id} guide={g} />
              ))}
            </ul>
          )}
        </div>
      </div>
    </Card>
  )
}

function Byline({ data }: { data: GuidesResponse }) {
  const toast = useToast()
  const set = useSetDisplayName()
  if (data.displayNameOptions.length === 0) return null
  return (
    <FormField label="Shown as" hint="The RSN that names you on pages you write.">
      {({ id }) => (
        <Select
          id={id}
          value={data.displayName}
          onChange={(e) =>
            set.mutate(e.target.value, { onError: (err) => toast.error(errorMessage(err)) })
          }
        >
          {!data.displayNameOptions.includes(data.displayName) && (
            <option value={data.displayName}>{data.displayName}</option>
          )}
          {data.displayNameOptions.map((o) => (
            <option key={o} value={o}>
              {o}
            </option>
          ))}
        </Select>
      )}
    </FormField>
  )
}

/** Owner and Site Administrator: the point rank members need to edit guides. */
function MinimumRank() {
  const toast = useToast()
  const settings = useGuideSettings(true)
  const ranks = useRankThresholds()
  const set = useSetGuideMinimumRank()
  const options = (ranks.data?.thresholds ?? [])
    .filter((t) => t.rank.id !== null)
    .sort((a, b) => a.pointsRequired - b.pointsRequired)
  if (!settings.data || options.length === 0) return null
  return (
    <FormField label="Minimum rank to edit" hint="Staff can always edit.">
      {({ id }) => (
        <Select
          id={id}
          value={settings.data.minimumRankId ?? ''}
          onChange={(e) =>
            set.mutate(Number(e.target.value), {
              onSuccess: () => toast.success('Saved.'),
              onError: (err) => toast.error(errorMessage(err)),
            })
          }
        >
          {options.map((t) => (
            <option key={t.rank.id!} value={t.rank.id!}>
              {t.rank.name}
            </option>
          ))}
        </Select>
      )}
    </FormField>
  )
}

function GuidesBody({ data }: { data: GuidesResponse }) {
  const { user } = useAuth()
  const [query, setQuery] = useState('')
  const [adding, setAdding] = useState(false)
  const [showAdmin, setShowAdmin] = useState(false)
  const q = query.trim().toLowerCase()
  const matches = q
    ? data.sections.flatMap((s) => s.guides).filter((g) => g.name.toLowerCase().includes(q))
    : []

  return (
    <>
      <PageHeader
        title="Guides"
        description="Clan-written guides. Anyone can read; members of high enough rank can write."
        actions={
          data.canEdit && (
            <Button
              leftIcon={<Plus aria-hidden className="size-4" />}
              onClick={() => setAdding(true)}
            >
              New page
            </Button>
          )
        }
      />
      {!data.canEdit && (
        <p className="text-muted mb-4 text-sm">Reach {data.minimumRankName} to write guides.</p>
      )}
      <div className="relative mb-6">
        <Search
          aria-hidden
          className="text-muted absolute top-1/2 left-3 size-4 -translate-y-1/2"
        />
        <Input
          type="search"
          aria-label="Search guides"
          placeholder="Search guides by title"
          className="pl-9"
          value={query}
          onChange={(e) => setQuery(e.target.value)}
        />
      </div>

      {q ? (
        <Card>
          {matches.length === 0 ? (
            <p className="text-muted">No guides match "{query}".</p>
          ) : (
            <ul>
              {matches.map((g) => (
                <GuideLink key={g.id} guide={g} />
              ))}
            </ul>
          )}
        </Card>
      ) : data.sections.length === 0 ? (
        <EmptyState title="No sections yet" description="Staff add sections to start the guides." />
      ) : (
        <div className="flex flex-col gap-3">
          {data.sections.map((s) => (
            <SectionButton key={s.id} name={s.name} guides={s.guides} />
          ))}
        </div>
      )}

      <div className="mt-10 grid gap-4 sm:grid-cols-2">
        <Byline data={data} />
        {user && hasOwnerAccess(user.appRole) && <MinimumRank />}
      </div>

      {data.canAdmin && (
        <section className="mt-10" aria-label="Staff tools">
          <Button variant="secondary" size="sm" onClick={() => setShowAdmin((s) => !s)}>
            {showAdmin ? 'Hide staff tools' : 'Manage sections and archive'}
          </Button>
          {showAdmin && (
            <Card className="mt-3 flex flex-col gap-6">
              <SectionManager sections={data.sections} />
              <div>
                <h2 className="mb-2 font-semibold">Archived pages</h2>
                {data.archived.length === 0 ? (
                  <p className="text-muted text-sm">Nothing archived.</p>
                ) : (
                  <ul>
                    {data.archived.map((g) => (
                      <GuideLink key={g.id} guide={g} />
                    ))}
                  </ul>
                )}
              </div>
            </Card>
          )}
        </section>
      )}

      {adding && <NewPageDialog open onClose={() => setAdding(false)} sections={data.sections} />}
    </>
  )
}

/** Members-only Guides home: a button per section, title search, and staff tools. */
export function Component() {
  const query = useGuides()
  return (
    <div className="bg-bg min-h-screen">
      <SiteNav />
      <main className="mx-auto max-w-4xl px-4 py-10 sm:px-6 sm:py-14">
        {query.isPending ? (
          <Skeleton className="h-48" />
        ) : query.isError ? (
          <ErrorState
            error={query.error}
            title="Could not load the guides"
            onRetry={query.refetch}
          />
        ) : (
          <GuidesBody data={query.data} />
        )}
      </main>
    </div>
  )
}
