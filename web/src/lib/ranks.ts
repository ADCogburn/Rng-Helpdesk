import { STAFF_RANKS, type AppRole, type Rank } from '@/api/types'
import { ADMIN_ROLES } from '@/auth/roles'

/**
 * Staff ranks colour by name (`--color-rank-<name>` in index.css). Point ranks colour by id
 * (`--color-rank-point-<id>`), so renaming a rank keeps its colour; a rank without one is muted.
 */
export function rankColorVar(rank: Rank): string {
  return rank.id === null
    ? `var(--color-rank-${rank.name.toLowerCase()})`
    : `var(--color-rank-point-${rank.id}, var(--color-muted))`
}

/** Stable identity of a rank for map keys and React keys: ids never change, staff names are fixed. */
export function rankKey(rank: Rank): string {
  return rank.id === null ? `staff:${rank.name}` : `point:${rank.id}`
}

/** The form a rank takes in a URL: the id for a point rank, the name for a staff rank. */
export function rankParam(rank: Rank): string {
  return rank.id === null ? rank.name : String(rank.id)
}

export function isPointRank(rank: Rank): boolean {
  return rank.id !== null
}

/** Position of a staff rank, lowest first; -1 for a point rank. */
export function staffTier(rank: Rank): number {
  return rank.id === null ? (STAFF_RANKS as readonly string[]).indexOf(rank.name) : -1
}

/** Administrator, Deputy Owner and Owner are bronze, silver and gold keys; the rest are gems. */
export type RankIconKind = 'key' | 'gem'

export function rankIconKind(rank: Rank): RankIconKind {
  return rank.id === null && ['Administrator', 'DeputyOwner', 'Owner'].includes(rank.name)
    ? 'key'
    : 'gem'
}

/** "DeputyOwner" -> "Deputy Owner" */
export function rankLabel(rank: Rank): string {
  return rank.name.replace(/([a-z])([A-Z])/g, '$1 $2')
}

export function isAdminRole(role: AppRole | undefined | null): boolean {
  return !!role && ADMIN_ROLES.includes(role)
}

/** The Site Administrator is hidden, so it is always labelled Administrator. */
export function roleLabel(role: AppRole): string {
  if (role === 'SiteAdministrator') return 'Administrator'
  return role.replace(/([a-z])([A-Z])/g, '$1 $2')
}
