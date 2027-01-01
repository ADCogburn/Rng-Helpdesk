import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../client'
import { queryKeys } from '../queryKeys'
import type {
  AddPointRankRequest,
  RenamePointRankRequest,
  AppRole,
  CreateUserRequest,
  CreateUserResponse,
  MemberSignInNameResponse,
  Rank,
  RankThresholdsResponse,
  ResetMemberPasswordResponse,
  UpdateRankThresholdRequest,
} from '../types'

const enc = encodeURIComponent

export function useCreateUser() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: CreateUserRequest) => api.post<CreateUserResponse>('/admin/create', body),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: queryKeys.users.list })
      void qc.invalidateQueries({ queryKey: ['public'] })
    },
  })
}

export type AdminAction = 'promote' | 'demote' | 'deactivate' | 'reactivate'

/** promote / demote / deactivate / reactivate a user by id. */
export function useAdminAction(action: AdminAction) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => api.post(`/admin/${enc(id)}/${action}`),
    onSuccess: (_data, id) => {
      void qc.invalidateQueries({ queryKey: queryKeys.users.detail(id) })
      void qc.invalidateQueries({ queryKey: ['users', id] })
      void qc.invalidateQueries({ queryKey: queryKeys.users.list })
      void qc.invalidateQueries({ queryKey: ['public'] })
    },
  })
}

/** Sets a member's staff rank, or Member to remove it. Owner-level staff only. */
export function useSetRole() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, role }: { id: string; role: AppRole }) =>
      api.put(`/admin/${enc(id)}/role`, { role }),
    onSuccess: (_data, { id }) => {
      void qc.invalidateQueries({ queryKey: queryKeys.users.detail(id) })
      void qc.invalidateQueries({ queryKey: ['users', id] })
      void qc.invalidateQueries({ queryKey: queryKeys.users.list })
      void qc.invalidateQueries({ queryKey: ['public'] })
    },
  })
}

export const usePromoteUser = () => useAdminAction('promote')
export const useDemoteUser = () => useAdminAction('demote')
export const useDeactivateUser = () => useAdminAction('deactivate')
export const useReactivateUser = () => useAdminAction('reactivate')

export const useRankThresholds = () =>
  useQuery({
    queryKey: queryKeys.rankThresholds,
    queryFn: () => api.get<RankThresholdsResponse>('/rankthresholds'),
  })

export function useUpdateRankThreshold() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ rank, pointsRequired }: { rank: Rank } & UpdateRankThresholdRequest) =>
      api.put(
        rank.id === null ? `/rankthresholds/staff/${enc(rank.name)}` : `/rankthresholds/${rank.id}`,
        { pointsRequired },
      ),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.rankThresholds }),
  })
}

/** Adding, renaming or deleting a point rank changes names and ladders shown across the app. */
function useRankLadderMutation<TVars>(mutationFn: (vars: TVars) => Promise<unknown>) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: () =>
      Promise.all([
        qc.invalidateQueries({ queryKey: queryKeys.rankThresholds }),
        qc.invalidateQueries({ queryKey: ['public'] }),
        qc.invalidateQueries({ queryKey: ['users'] }),
      ]),
  })
}

export const useAddPointRank = () =>
  useRankLadderMutation((body: AddPointRankRequest) => api.post('/rankthresholds', body))

export const useRenamePointRank = () =>
  useRankLadderMutation(({ id, name }: { id: number } & RenamePointRankRequest) =>
    api.put(`/rankthresholds/${id}/name`, { name }),
  )

export const useSetPointRankIcon = () =>
  useRankLadderMutation(({ id, icon }: { id: number; icon: string | null }) =>
    api.put(`/rankthresholds/${id}/icon`, { icon }),
  )

export const useDeletePointRank = () =>
  useRankLadderMutation((id: number) => api.delete(`/rankthresholds/${id}`))

/** A member's sign-in name and its change history (staff only). */
export const useMemberSignInName = (id: string) =>
  useQuery({
    queryKey: queryKeys.users.signInName(id),
    queryFn: () => api.get<MemberSignInNameResponse>(`/admin/${enc(id)}/sign-in-name`),
  })

export function useChangeMemberSignInName(id: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (signInName: string) => api.put(`/admin/${enc(id)}/sign-in-name`, { signInName }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.users.signInName(id) }),
  })
}

/** Resets a member's password to a temporary one they must change at next sign-in (staff only). */
export const useResetMemberPassword = (id: string) =>
  useMutation({
    mutationFn: () => api.post<ResetMemberPasswordResponse>(`/admin/${enc(id)}/reset-password`),
  })

export interface ActivityPointsSettings {
  minimumXp: number
  points: number
  updatedBy: string | null
  updatedUtc: string | null
}

/** Monthly activity award settings (Owner-level staff only). */
export const useActivityPointsSettings = () =>
  useQuery({
    queryKey: queryKeys.activityPoints,
    queryFn: () => api.get<ActivityPointsSettings>('/activity-points/settings'),
  })

export function useSaveActivityPointsSettings() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: { minimumXp: number; points: number }) =>
      api.put('/activity-points/settings', body),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.activityPoints }),
  })
}

export interface RecentPointChange {
  userId: string
  name: string
  delta: number
  reason: string
  source: 'Activity' | 'Event' | 'Other'
  occurredAt: string
  rankBefore: { id: number | null; name: string } | null
  rankAfter: { id: number | null; name: string } | null
}

/** Newest point changes across all members (any staff role). */
export const useRecentPointChanges = () =>
  useQuery({
    queryKey: queryKeys.recentPointChanges,
    queryFn: () => api.get<RecentPointChange[]>('/recent-changes/points?take=300'),
  })

export interface NewsletterSummary {
  month: string
  title: string
  status: 'Draft' | 'Posted'
  postedUtc: string | null
}

export interface NewslettersResponse {
  /** False while no news channel is configured: no drafts are created. */
  enabled: boolean
  items: NewsletterSummary[]
}

export interface Newsletter {
  month: string
  title: string
  body: string
  status: 'Draft' | 'Posted'
  createdUtc: string
  editedUtc: string | null
  postedUtc: string | null
  postedBy: string | null
}

/** The monthly newsletters, newest first (Owner-level staff only). */
export const useNewsletters = () =>
  useQuery({
    queryKey: queryKeys.newsletters.all,
    queryFn: () => api.get<NewslettersResponse>('/newsletters'),
  })

export const useNewsletter = (month: string | null) =>
  useQuery({
    queryKey: queryKeys.newsletters.detail(month ?? ''),
    queryFn: () => api.get<Newsletter>(`/newsletters/${enc(month ?? '')}`),
    enabled: month !== null,
  })

export function useSaveNewsletter(month: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: { title: string; body: string }) =>
      api.put(`/newsletters/${enc(month)}`, body),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.newsletters.all }),
  })
}

export function usePostNewsletter(month: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: () => api.post(`/newsletters/${enc(month)}/post`),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.newsletters.all }),
  })
}

/** The Dink config served at `GET /dink/config`, shown for editing (Owner-level staff). */
export const useDinkConfig = (enabled = true) =>
  useQuery({
    enabled,
    queryKey: queryKeys.dinkConfig,
    queryFn: () => api.get<unknown>('/dink/config'),
  })

/** Replaces the Dink config; the API rejects anything that is not valid JSON. */
export function useSaveDinkConfig() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (config: unknown) => api.put('/dink/config', config),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.dinkConfig }),
  })
}

export interface DinkTypeWebhook {
  type: string
  label: string
  /** True when the type has its own webhook; false means it uses Primary. */
  hasOverride: boolean
  webhookMasked: string
  /** True when the type is switched off. */
  drop: boolean
}

export interface DinkPrimaryWebhook {
  hasWebhook: boolean
  webhookMasked: string
}

export interface DinkTokenStatus {
  exists: boolean
  rotatedUtc: string | null
}

export interface DinkLogItem {
  id: number
  receivedUtc: string
  type: string | null
  rsn: string | null
  accepted: boolean
  outcome: string
  reason: string
  discordOutcome: string | null
  payloadJson: string | null
}

export interface DinkLogFilters {
  outcome?: string
  type?: string
  rsn?: string
  from?: string
  to?: string
  page?: number
  pageSize?: number
}

export interface DinkLogPage {
  items: DinkLogItem[]
  page: number
  pageSize: number
  total: number
}

/** Every Dink type with its masked webhook (Owner-level staff). */
export const useDinkRouting = () =>
  useQuery({
    queryKey: queryKeys.dinkRouting,
    queryFn: () =>
      api.get<{ primary: DinkPrimaryWebhook; types: DinkTypeWebhook[] }>('/dink/routing'),
  })

/** Sets a type's override: a blank webhook means "use Primary", and `drop` switches the type off. */
export function useSetDinkWebhook() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ type, webhookUrl, drop }: { type: string; webhookUrl: string; drop: boolean }) =>
      api.put(`/dink/routing/types/${enc(type)}`, { webhookUrl, drop }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.dinkRouting }),
  })
}

/** Sets the Primary webhook; blank clears it. */
export function useSetDinkPrimaryWebhook() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (webhookUrl: string) => api.put('/dink/routing/primary', { webhookUrl }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.dinkRouting }),
  })
}

export const useDinkTokenStatus = () =>
  useQuery({
    queryKey: queryKeys.dinkToken,
    queryFn: () => api.get<DinkTokenStatus>('/dink/token'),
  })

/** Issues a new ingest token, returned once. The old one stops working at once. */
export function useRotateDinkToken() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: () => api.post<{ token: string }>('/dink/token/rotate'),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.dinkToken }),
  })
}

export const useDinkLog = (filters: DinkLogFilters) =>
  useQuery({
    queryKey: queryKeys.dinkLog(filters),
    queryFn: () => api.get<DinkLogPage>('/dink/log', { query: { ...filters } }),
    placeholderData: (prev) => prev,
  })

export type RankSyncStatus = 'NeedsRankUp' | 'ClanRankHigher' | 'Mismatch' | 'NotInGroup'

export interface RankSyncItem {
  userId: string
  rsn: string
  siteRank: string
  womRole: string | null
  status: RankSyncStatus
}

export interface RankSyncView {
  configured: boolean
  error: string | null
  items: RankSyncItem[]
}

/** Members whose site rank differs from their Wise Old Man clan role (any staff). */
export const useRankSync = () =>
  useQuery({
    queryKey: queryKeys.rankSync,
    queryFn: () => api.get<RankSyncView>('/admin/rank-sync'),
    staleTime: 5 * 60_000,
  })

/** Rank differences that call for an in-game change (everything but members missing from the group). */
export const rankDifferences = (items: RankSyncItem[]) =>
  items.filter((i) => i.status !== 'NotInGroup')
