import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../client'
import { queryKeys } from '../queryKeys'
import type {
  CreateGuidePageRequest,
  GuidePageResponse,
  GuideItemSearchResponse,
  GuideNamesResponse,
  GuideSettingsResponse,
  GuideVersionItem,
  GuidesResponse,
  SaveGuidePageRequest,
} from '../types'

export const useGuides = () =>
  useQuery({ queryKey: queryKeys.guides.all, queryFn: () => api.get<GuidesResponse>('/guides') })

/** Every live page's name and kind: resolves `[[ ]]` links and feeds the editor's suggestions. */
export const useGuideNames = () =>
  useQuery({
    queryKey: queryKeys.guides.names,
    queryFn: () => api.get<GuideNamesResponse>('/guides/names'),
  })

export const useGuidePage = (id: number) =>
  useQuery({
    queryKey: queryKeys.guides.page(id),
    queryFn: () => api.get<GuidePageResponse>(`/guides/${id}`),
  })

export const useGuideVersions = (id: number, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.guides.versions(id),
    queryFn: () => api.get<{ versions: GuideVersionItem[] }>(`/guides/${id}/versions`),
    enabled,
  })

export const useGuideSettings = (enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.guides.settings,
    queryFn: () => api.get<GuideSettingsResponse>('/guides/settings'),
    enabled,
  })

/** Any guides write refreshes every guides view. */
function useGuidesMutation<V, R = unknown>(fn: (v: V) => Promise<R>) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.guides.all }),
  })
}

export const useCreateGuidePage = () =>
  useGuidesMutation((body: CreateGuidePageRequest) => api.post<GuidePageResponse>('/guides', body))

export const useSaveGuidePage = (id: number) =>
  useGuidesMutation((body: SaveGuidePageRequest) =>
    api.put<GuidePageResponse>(`/guides/${id}`, body),
  )

export const useRevertGuidePage = (id: number) =>
  useGuidesMutation((v: { baseVersion: number; toVersion: number }) =>
    api.post<GuidePageResponse>(`/guides/${id}/revert`, v),
  )

/** lock, unlock, archive or restore. */
export const useGuideAction = (id: number) =>
  useGuidesMutation((action: 'lock' | 'unlock' | 'archive' | 'restore') =>
    api.post(`/guides/${id}/${action}`),
  )

export const useCreateGuideSection = () =>
  useGuidesMutation((name: string) => api.post('/guides/sections', { name }))
export const useRenameGuideSection = () =>
  useGuidesMutation((v: { id: number; name: string }) =>
    api.put(`/guides/sections/${v.id}`, { name: v.name }),
  )
export const useReorderGuideSections = () =>
  useGuidesMutation((sectionIds: number[]) => api.put('/guides/sections/order', { sectionIds }))
export const useDeleteGuideSection = () =>
  useGuidesMutation((id: number) => api.delete(`/guides/sections/${id}`))
export const useSetGuideMinimumRank = () =>
  useGuidesMutation((rankId: number) => api.put('/guides/settings/minimum-rank', { rankId }))
export const useSetDisplayName = () =>
  useGuidesMutation((name: string) => api.put('/guides/display-name', { name }))

/** Item search for the editor's "embed pic" dialog; idle until the term has two characters. */
export const useGuideItemSearch = (term: string) =>
  useQuery({
    queryKey: ['guides', 'items', term] as const,
    queryFn: () => api.get<GuideItemSearchResponse>('/guides/items/search', { query: { q: term } }),
    enabled: term.length >= 2,
    staleTime: 5 * 60_000,
    retry: false,
  })

/** Teach a typed name -> item icon link every editor then sees as a suggestion. */
export const useSaveGuideItemLink = () =>
  useGuidesMutation((v: { name: string; itemId: number }) => api.put('/guides/items/links', v))
/** Staff remove a taught link. */
export const useDeleteGuideItemLink = () =>
  useGuidesMutation((name: string) => api.delete('/guides/items/links', { query: { name } }))
