import { CalendarDays } from 'lucide-react'
import { Link } from 'react-router'
import { useEvents } from '@/api/hooks/events'
import type { EventView } from '@/api/types'
import { EnrollButton } from '@/components/events/EnrollButton'
import { SiteNav } from '@/components/layout/SiteNav'
import { Badge, Card, EmptyState, ErrorState, PageHeader, Skeleton } from '@/components/ui'
import { categoryLabel, statusLabel } from '@/lib/events'
import { formatDateTime } from '@/lib/format'

function EventRow({ event }: { event: EventView }) {
  return (
    <Card className="flex flex-wrap items-center justify-between gap-4">
      <div className="min-w-0">
        <div className="flex flex-wrap items-center gap-2">
          <Link to={`/events/${event.id}`} className="hover:text-primary text-lg font-semibold">
            {event.name}
          </Link>
          <Badge tone={event.status === 'Live' ? 'success' : 'neutral'}>
            {statusLabel[event.status]}
          </Badge>
          <Badge tone="primary">{categoryLabel[event.category]}</Badge>
        </div>
        <p className="text-muted mt-1 text-sm">
          {formatDateTime(event.startUtc)} to {formatDateTime(event.endUtc)} ·{' '}
          {event.participantCount} {event.participantCount === 1 ? 'participant' : 'participants'}
          {event.enrolled && ' · You are in'}
        </p>
      </div>
      <EnrollButton event={event} />
    </Card>
  )
}

/** Members-only dashboard of current and upcoming events, with past ones below. */
export function Component() {
  const query = useEvents()
  const events = query.data?.events ?? []
  const current = events.filter((e) => ['Live', 'Upcoming', 'Finalizing'].includes(e.status))
  const past = events.filter((e) => ['Completed', 'Cancelled'].includes(e.status))

  let body
  if (query.isPending) {
    body = <Skeleton className="h-28" />
  } else if (query.isError) {
    body = <ErrorState error={query.error} title="Could not load events" onRetry={query.refetch} />
  } else if (events.length === 0) {
    body = (
      <EmptyState
        icon={<CalendarDays aria-hidden />}
        title="No events yet"
        description="Clan events will show up here when staff create them."
      />
    )
  } else {
    body = (
      <>
        <section aria-label="Current and upcoming events" className="flex flex-col gap-3">
          {current.length === 0 ? (
            <p className="text-muted">Nothing is running or scheduled right now.</p>
          ) : (
            current.map((e) => <EventRow key={e.id} event={e} />)
          )}
        </section>
        {past.length > 0 && (
          <section aria-label="Past events" className="mt-10 flex flex-col gap-3">
            <h2 className="text-lg font-semibold">Past events</h2>
            {past.map((e) => (
              <EventRow key={e.id} event={e} />
            ))}
          </section>
        )}
      </>
    )
  }

  return (
    <div className="bg-bg min-h-screen">
      <SiteNav />
      <main className="mx-auto max-w-4xl px-4 py-10 sm:px-6 sm:py-14">
        <PageHeader title="Events" description="Join clan events and see how everyone is doing." />
        {body}
      </main>
    </div>
  )
}
