import { CalendarClock } from 'lucide-react'
import { Link } from 'react-router'
import { usePublicCurrentEvent } from '@/api/hooks/public'
import { Badge } from '@/components/ui'
import { categoryLabel, gainUnit, metricLabel } from '@/lib/events'
import { formatCompact, formatDateTime } from '@/lib/format'
import { SectionHeading } from './SectionHeading'

/**
 * The live event ending soonest, with its top three. Clicking it opens the members-only event page
 * (visitors are sent to sign in first). Left out entirely when nothing is live or it cannot load.
 */
export function CurrentEvent() {
  const query = usePublicCurrentEvent()
  const event = query.data?.event

  if (!event) return null

  const unit = gainUnit(event.category)

  return (
    <section
      id="current-event"
      className="mx-auto max-w-3xl scroll-mt-20 px-4 py-16 sm:px-6 sm:py-20"
    >
      <SectionHeading eyebrow="Happening now" title="Current event" />
      <Link
        to={`/events/${event.id}`}
        aria-label={`${event.name} event`}
        className="border-line bg-surface hover:border-primary/50 block rounded-xl border p-5 transition hover:-translate-y-0.5 sm:p-6"
      >
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3 className="text-xl font-bold">{event.name}</h3>
          <Badge tone="primary">{categoryLabel[event.category]}</Badge>
        </div>
        <p className="text-muted mt-1 flex items-center gap-1.5 text-sm">
          <CalendarClock aria-hidden className="size-4" />
          Ends {formatDateTime(event.endUtc)}
          {event.metrics.length > 0 && <> · {event.metrics.map(metricLabel).join(', ')}</>}
        </p>
        {event.standings.length === 0 ? (
          <p className="text-muted mt-4 text-sm">No standings yet.</p>
        ) : (
          <ol aria-label="Top three" className="mt-4 flex flex-col gap-2">
            {event.standings.map((s, i) => (
              <li
                key={`${s.rsn}-${i}`}
                className="bg-raised flex items-center justify-between gap-3 rounded-lg px-3 py-2"
              >
                <span className="flex min-w-0 items-center gap-3">
                  <span className="text-primary w-6 font-bold tabular-nums">{s.place}</span>
                  <span className="truncate font-medium">{s.rsn}</span>
                </span>
                <span className="tabular-nums">
                  {formatCompact(s.gain)} {unit}
                </span>
              </li>
            ))}
          </ol>
        )}
        <p className="text-primary mt-4 text-sm font-medium">View event (members only) →</p>
      </Link>
    </section>
  )
}
