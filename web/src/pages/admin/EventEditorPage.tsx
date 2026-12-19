import { useMemo } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { useEvent } from '@/api/hooks/events'
import { draftFromEvent, emptyDraft } from '@/components/admin/events/eventForm'
import { EventForm } from '@/components/admin/events/EventForm'
import { Card, ErrorState, PageHeader, Skeleton, buttonClass, useToast } from '@/components/ui'

/** Serves both `/admin/events/new` and `/admin/events/:id`. */
export function Component() {
  const { id } = useParams()
  const eventId = id ? Number(id) : undefined
  const navigate = useNavigate()
  const toast = useToast()
  const detail = useEvent(eventId)
  const initial = useMemo(
    () => (detail.data ? draftFromEvent(detail.data.event) : emptyDraft()),
    [detail.data],
  )

  const body = () => {
    if (eventId === undefined) return <EventForm initial={initial} onSaved={done} />
    if (detail.isError)
      return (
        <ErrorState
          error={detail.error}
          title="Couldn't load the event"
          onRetry={() => detail.refetch()}
        />
      )
    if (!detail.data) return <Skeleton className="h-64" />
    return (
      <EventForm
        key={detail.data.event.id}
        eventId={eventId}
        status={detail.data.event.status}
        initial={initial}
        onSaved={done}
      />
    )
  }

  function done() {
    toast.success(eventId === undefined ? 'Event created' : 'Event saved')
    void navigate('/admin/events')
  }

  return (
    <>
      <PageHeader
        title={eventId === undefined ? 'New event' : 'Edit event'}
        actions={
          <Link to="/admin/events" className={buttonClass('secondary', 'md')}>
            Back to events
          </Link>
        }
      />
      <Card padding="lg" className="max-w-3xl">
        {body()}
      </Card>
    </>
  )
}
