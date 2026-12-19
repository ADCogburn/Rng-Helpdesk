import { useEnrollment } from '@/api/hooks/events'
import { errorMessage } from '@/api/errors'
import type { EventView } from '@/api/types'
import { Button, useToast } from '@/components/ui'

/** Join or leave an event. Not offered once the event is over; auto-enrolled events can still be left. */
export function EnrollButton({ event }: { event: EventView }) {
  const toast = useToast()
  const enrollment = useEnrollment(event.id)

  if (event.status !== 'Upcoming' && event.status !== 'Live') return null

  const join = !event.enrolled

  return (
    <Button
      size="sm"
      variant={join ? 'primary' : 'secondary'}
      loading={enrollment.isPending}
      onClick={() =>
        enrollment.mutate(join, {
          onSuccess: () => toast.success(join ? 'You joined the event.' : 'You left the event.'),
          onError: (e) => toast.error(errorMessage(e)),
        })
      }
    >
      {join ? 'Join event' : 'Leave event'}
    </Button>
  )
}
