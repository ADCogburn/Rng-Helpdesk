import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../client'
import { queryKeys } from '../queryKeys'
import type { ClanEvent, EventDetail } from '../types'

export const useEvents = () =>
  useQuery({
    queryKey: queryKeys.events.list,
    queryFn: async () => (await api.get<{ events: ClanEvent[] }>('/events')).events,
  })

export const useEvent = (id: number) =>
  useQuery({
    queryKey: queryKeys.events.detail(id),
    queryFn: () => api.get<EventDetail>(`/events/${id}`),
    enabled: Number.isFinite(id),
  })

/** Join (`enroll`) or leave an event. Refreshes every event view. */
export function useEnrollment(id: number) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (join: boolean) =>
      join ? api.post(`/events/${id}/enroll`) : api.delete(`/events/${id}/enroll`),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.events.all }),
  })
}
