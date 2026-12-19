import { ArrowLeft } from 'lucide-react'
import { Link, useParams } from 'react-router'
import { useEvent } from '@/api/hooks/events'
import { EnrollButton } from '@/components/events/EnrollButton'
import { SiteNav } from '@/components/layout/SiteNav'
import { Badge, Card, ErrorState, PageHeader, Skeleton } from '@/components/ui'
import { categoryLabel, gainUnit, metricLabel, statusLabel } from '@/lib/events'
import { formatDateTime, formatNumber } from '@/lib/format'

export function Component() {
  const id = Number(useParams().id)
  const query = useEvent(id)

  let body
  if (query.isPending) {
    body = <Skeleton className="h-48" />
  } else if (query.isError) {
    body = (
      <ErrorState error={query.error} title="Could not load this event" onRetry={query.refetch} />
    )
  } else {
    const { event, participants } = query.data
    const unit = gainUnit(event.category)
    const done = event.status === 'Completed'

    body = (
      <>
        <PageHeader
          title={event.name}
          description={`${formatDateTime(event.startUtc)} to ${formatDateTime(event.endUtc)}`}
          actions={<EnrollButton event={event} />}
        />
        <div className="mb-6 flex flex-wrap gap-2">
          <Badge tone={event.status === 'Live' ? 'success' : 'neutral'}>
            {statusLabel[event.status]}
          </Badge>
          <Badge tone="primary">{categoryLabel[event.category]}</Badge>
          {event.metrics.map((m) => (
            <Badge key={m}>{metricLabel(m)}</Badge>
          ))}
          {event.targetAmount != null && (
            <Badge>Target {formatNumber(event.targetAmount)} xp</Badge>
          )}
        </div>
        {event.description && <p className="mb-6 whitespace-pre-line">{event.description}</p>}
        <Card padding="none">
          <h2 className="border-line border-b px-5 py-3 font-semibold">
            Participants ({participants.length})
          </h2>
          {participants.length === 0 ? (
            <p className="text-muted px-5 py-4 text-sm">Nobody has joined yet.</p>
          ) : (
            <ul className="divide-line divide-y">
              {participants.map((p) => (
                <li key={p.userId} className="flex items-center justify-between gap-3 px-5 py-2.5">
                  <span className="flex min-w-0 items-center gap-3">
                    <span className="text-primary w-6 font-bold tabular-nums">{p.place ?? ''}</span>
                    <span className="truncate">{p.rsn ?? 'Unknown'}</span>
                  </span>
                  {done && p.gain != null && (
                    <span className="text-muted text-sm tabular-nums">
                      {formatNumber(p.gain)} {unit}
                      {p.pointsAwarded > 0 && ` · +${p.pointsAwarded} pts`}
                    </span>
                  )}
                </li>
              ))}
            </ul>
          )}
        </Card>
      </>
    )
  }

  return (
    <div className="bg-bg min-h-screen">
      <SiteNav />
      <main className="mx-auto max-w-4xl px-4 py-10 sm:px-6 sm:py-14">
        <Link
          to="/events"
          className="text-muted hover:text-fg mb-4 inline-flex items-center gap-1 text-sm"
        >
          <ArrowLeft aria-hidden className="size-4" /> All events
        </Link>
        {body}
      </main>
    </div>
  )
}
