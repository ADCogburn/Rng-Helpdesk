import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../client'
import { queryKeys } from '../queryKeys'
import type { EventDetailResponse, GetEventsResponse, SaveEventRequest } from '../types'

export const useEvents = () =>
  useQuery({ queryKey: queryKeys.events.all, queryFn: () => api.get<GetEventsResponse>('/events') })

export const useEvent = (id: number | undefined) =>
  useQuery({
    queryKey: queryKeys.events.detail(id ?? 0),
    queryFn: () => api.get<EventDetailResponse>(`/events/${id}`),
    enabled: id !== undefined,
  })

/** Creates an event, or replaces an existing one when `id` is given. */
export function useSaveEvent(id?: number) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: SaveEventRequest) =>
      id === undefined
        ? api.post<unknown>('/events', body)
        : api.put<unknown>(`/events/${id}`, body),
    onSuccess: () => void qc.invalidateQueries({ queryKey: queryKeys.events.all }),
  })
}

export function useCancelEvent() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => api.post(`/events/${id}/cancel`),
    onSuccess: () => void qc.invalidateQueries({ queryKey: queryKeys.events.all }),
  })
}

/** Join (`join` true) or leave an event. Refreshes every event view. */
export function useEnrollment(id: number) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (join: boolean) =>
      join ? api.post(`/events/${id}/enroll`) : api.delete(`/events/${id}/enroll`),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.events.all }),
  })
}
