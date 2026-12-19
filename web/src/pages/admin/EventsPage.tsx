import { CalendarPlus, TriangleAlert } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { errorMessage } from '@/api/errors'
import { useCancelEvent, useEvents } from '@/api/hooks/events'
import type { EventStatus, EventView } from '@/api/types'
import { categoryLabels } from '@/components/admin/events/eventForm'
import {
  Badge,
  Button,
  ConfirmDialog,
  EmptyState,
  ErrorState,
  PageHeader,
  Skeleton,
  Table,
  TableBody,
  TableHead,
  Td,
  Th,
  Tr,
  buttonClass,
  useToast,
  type BadgeTone,
} from '@/components/ui'
import { formatDateTime } from '@/lib/format'

const statusTone: Record<EventStatus, BadgeTone> = {
  Upcoming: 'info',
  Live: 'success',
  Finalizing: 'warning',
  Completed: 'neutral',
  Cancelled: 'danger',
}

const isOpen = (e: EventView) => e.status === 'Upcoming' || e.status === 'Live'

export function Component() {
  const events = useEvents()
  const cancel = useCancelEvent()
  const toast = useToast()
  const [cancelling, setCancelling] = useState<EventView | null>(null)

  const list = [...(events.data?.events ?? [])].sort(
    (a, b) => new Date(b.startUtc).getTime() - new Date(a.startUtc).getTime(),
  )

  return (
    <>
      <PageHeader
        title="Events"
        description="Create, edit and cancel clan events."
        actions={
          <Link to="/admin/events/new" className={buttonClass('primary', 'md')}>
            <CalendarPlus aria-hidden className="size-4" /> New event
          </Link>
        }
      />

      {events.isError ? (
        <ErrorState
          error={events.error}
          title="Couldn't load events"
          onRetry={() => events.refetch()}
        />
      ) : events.isPending ? (
        <Skeleton className="h-40" />
      ) : list.length === 0 ? (
        <EmptyState title="No events yet" description="Create the first one." />
      ) : (
        <Table>
          <TableHead>
            <tr>
              <Th>Event</Th>
              <Th>Status</Th>
              <Th>Runs</Th>
              <Th align="right">Players</Th>
              <Th align="right">Actions</Th>
            </tr>
          </TableHead>
          <TableBody>
            {list.map((e) => (
              <Tr key={e.id}>
                <Td>
                  <div className="font-medium">{e.name}</div>
                  <div className="text-muted text-xs">
                    {categoryLabels[e.category]} · {e.metrics.join(', ')}
                  </div>
                  {e.womWarning && (
                    <div className="text-warning mt-1 flex items-start gap-1 text-xs">
                      <TriangleAlert aria-hidden className="mt-0.5 size-3.5 shrink-0" />
                      <span>Wise Old Man sync failing: {e.womWarning}</span>
                    </div>
                  )}
                </Td>
                <Td>
                  <Badge tone={statusTone[e.status]}>{e.status}</Badge>
                </Td>
                <Td className="text-muted whitespace-nowrap">
                  {formatDateTime(e.startUtc)} to {formatDateTime(e.endUtc)}
                </Td>
                <Td align="right" numeric>
                  {e.participantCount}
                </Td>
                <Td align="right">
                  {isOpen(e) && (
                    <div className="flex justify-end gap-2">
                      <Link to={`/admin/events/${e.id}`} className={buttonClass('secondary', 'sm')}>
                        Edit
                      </Link>
                      <Button size="sm" variant="ghost" onClick={() => setCancelling(e)}>
                        Cancel
                      </Button>
                    </div>
                  )}
                </Td>
              </Tr>
            ))}
          </TableBody>
        </Table>
      )}

      <ConfirmDialog
        open={cancelling !== null}
        title="Cancel this event?"
        description={`"${cancelling?.name ?? ''}" is removed from Wise Old Man and no points are awarded. This can't be undone.`}
        confirmLabel="Cancel event"
        cancelLabel="Keep event"
        tone="danger"
        loading={cancel.isPending}
        onCancel={() => setCancelling(null)}
        onConfirm={() =>
          cancel.mutate(cancelling!.id, {
            onSuccess: () => {
              toast.success('Event cancelled')
              setCancelling(null)
            },
            onError: (err) => {
              toast.error(errorMessage(err, 'Could not cancel the event.'))
              setCancelling(null)
            },
          })
        }
      />
    </>
  )
}
