import { useQuery } from '@tanstack/react-query'
import { api } from '../client'
import { queryKeys } from '../queryKeys'
import type {
  PublicBigDropsResponse,
  PublicCurrentEventResponse,
  PublicClogHiscoresResponse,
  PublicDeathHiscoresResponse,
  PublicLootHiscoresResponse,
  PublicOverviewResponse,
  PublicRanksResponse,
} from '../types'

export const usePublicOverview = () =>
  useQuery({
    queryKey: queryKeys.public.overview,
    queryFn: () => api.get<PublicOverviewResponse>('/public/overview'),
    staleTime: 60_000,
  })

export const usePublicRanks = () =>
  useQuery({
    queryKey: queryKeys.public.ranks,
    queryFn: () => api.get<PublicRanksResponse>('/public/ranks'),
    staleTime: 5 * 60_000,
  })

export const usePublicBigDrops = () =>
  useQuery({
    queryKey: queryKeys.public.bigDrops,
    queryFn: () => api.get<PublicBigDropsResponse>('/public/big-drops'),
    staleTime: 60_000,
  })

export const usePublicCurrentEvent = () =>
  useQuery({
    queryKey: queryKeys.public.currentEvent,
    queryFn: () => api.get<PublicCurrentEventResponse>('/public/current-event'),
    staleTime: 60_000,
  })

export const usePublicLootHiscores = () =>
  useQuery({
    queryKey: queryKeys.public.lootHiscores,
    queryFn: () => api.get<PublicLootHiscoresResponse>('/public/loot-hiscores'),
    staleTime: 60_000,
  })

export const usePublicDeathHiscores = () =>
  useQuery({
    queryKey: queryKeys.public.deathHiscores,
    queryFn: () => api.get<PublicDeathHiscoresResponse>('/public/death-hiscores'),
    staleTime: 60_000,
  })

export const usePublicClogHiscores = () =>
  useQuery({
    queryKey: queryKeys.public.clogHiscores,
    queryFn: () => api.get<PublicClogHiscoresResponse>('/public/clog-hiscores'),
    staleTime: 60_000,
  })
